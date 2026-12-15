using GreenLoot.Application.Actiuni;
using GreenLoot.Application.Common;
using GreenLoot.Application.Gamificare;
using GreenLoot.Domain.Audit;
using GreenLoot.Domain.Entities;
using GreenLoot.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace GreenLoot.Application.Validare;

public interface IValidareService
{
    Task<RezultatActiune<ListaValidareDto>> ListaAsync(
        Guid utilizatorId, bool esteAdmin, Guid actiuneId, CancellationToken ct);

    Task<RezultatActiune<RaspunsValidare>> ValideazaAsync(
        Guid utilizatorId, bool esteAdmin, Guid actiuneId, ValidareRequest cerere, CancellationToken ct);
}

// W09. Coordonatorul își validează acțiunea DESFASURATA în cel mult 7 zile de la sfârșit;
// după aceea acțiunea e NEVALIDATA și o validează doar administratorul (raport, 8.4 și E11).
public class ValidareService(
    IGreenLootDbContext db,
    IGamificareService gamificare,
    IDateVoluntari voluntari) : IValidareService
{
    public const int ZileValidareCoordonator = 7;
    public const int MaxRecunoasteriPeActiune = 3;   // același prag ca în triggerul t_recunoastere_bi
    public const short ProcentBoost = 10;            // item „Boost +10% XP” (CF-C12)
    public const int ZileValabilitateBoost = 30;

    public async Task<RezultatActiune<ListaValidareDto>> ListaAsync(
        Guid utilizatorId, bool esteAdmin, Guid actiuneId, CancellationToken ct)
    {
        var actiune = await db.Actiuni.AsNoTracking()
            .Include(a => a.Materiale).ThenInclude(m => m.Material)
            .SingleOrDefaultAsync(a => a.Id == actiuneId, ct);

        if (actiune is null)
            return RezultatActiune<ListaValidareDto>.Negasita();

        if (!esteAdmin && actiune.CoordonatorId != utilizatorId)
            return RezultatActiune<ListaValidareDto>.Interzis("Nu poți vedea înscrișii acțiunii altui coordonator.");

        var inscrieri = await db.Inscrieri.AsNoTracking()
            .Where(i => i.ActiuneId == actiuneId && (i.Status == StatusInscriere.INSCRIS || i.Status == StatusInscriere.PREZENT_NEVALIDAT))
            .Select(i => new { i.Id, i.VoluntarId })
            .ToListAsync(ct);

        var date = await voluntari.DupaIdAsync(inscrieri.Select(i => i.VoluntarId), ct);
        var blocare = MotivBlocare(actiune, utilizatorId, esteAdmin, DateTime.UtcNow);

        var lista = new ListaValidareDto
        {
            ActiuneId = actiune.Id,
            Titlu = actiune.Titlu,
            Status = actiune.Status.ToString(),
            Inceput = actiune.Inceput.LaUtc(),
            Sfarsit = actiune.Sfarsit.LaUtc(),
            DurataOre = Durata(actiune),
            Materiale = actiune.Materiale
                .Select(m => new MaterialDto { Id = m.MaterialId, Denumire = m.Material.Denumire })
                .ToList(),
            Inscrisi = inscrieri
                .Where(i => date.ContainsKey(i.VoluntarId))
                .Select(i => new InscrisPentruValidareDto
                {
                    InscriereId = i.Id,
                    Nume = date[i.VoluntarId].Nume,
                    Prenume = date[i.VoluntarId].Prenume,
                    Email = date[i.VoluntarId].Email
                })
                .OrderBy(i => i.Nume).ThenBy(i => i.Prenume)
                .ToList(),
            PoateValida = blocare is null,
            MotivBlocare = blocare?.Mesaj,
            DeAdministrator = esteAdmin,
            PoateRecunoaste = blocare is null && !esteAdmin,
            MaxRecunoasteri = MaxRecunoasteriPeActiune
        };

        return RezultatActiune<ListaValidareDto>.Ok(lista);
    }

    public async Task<RezultatActiune<RaspunsValidare>> ValideazaAsync(
        Guid utilizatorId, bool esteAdmin, Guid actiuneId, ValidareRequest cerere, CancellationToken ct)
    {
        var strategie = db.Database.CreateExecutionStrategy();

        return await strategie.ExecuteAsync(async () =>
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct);

            // blochez acțiunea: jobul nu o poate muta în NEVALIDATA cât o validez
            var gasite = await db.Actiuni
                .FromSql($"SELECT * FROM actiune WHERE id = {actiuneId} FOR UPDATE")
                .ToListAsync(ct);
            var actiune = gasite.SingleOrDefault();

            if (actiune is null)
                return RezultatActiune<RaspunsValidare>.Negasita();

            var acum = DateTime.UtcNow;
            var blocare = MotivBlocare(actiune, utilizatorId, esteAdmin, acum);
            if (blocare is not null)
            {
                return blocare.Value.Interzis
                    ? RezultatActiune<RaspunsValidare>.Interzis(blocare.Value.Mesaj)
                    : RezultatActiune<RaspunsValidare>.Conflict(blocare.Value.Mesaj);
            }

            var inscrieri = await db.Inscrieri
                .Where(i => i.ActiuneId == actiuneId && (i.Status == StatusInscriere.INSCRIS || i.Status == StatusInscriere.PREZENT_NEVALIDAT))
                .ToListAsync(ct);

            var materialeActiune = await db.ActiuniMateriale
                .Where(m => m.ActiuneId == actiuneId)
                .Select(m => m.MaterialId)
                .ToListAsync(ct);

            var erori = Valideaza(cerere, inscrieri, Durata(actiune), materialeActiune, esteAdmin);
            if (erori.Count > 0)
                return RezultatActiune<RaspunsValidare>.Invalid(erori);

            foreach (var decizie in cerere.Decizii)
            {
                var inscriere = inscrieri.Single(i => i.Id == decizie.InscriereId);
                inscriere.Status = decizie.Prezent ? StatusInscriere.VALIDAT : StatusInscriere.ABSENT;
                inscriere.OreValidate = decizie.Prezent ? decizie.Ore : null;
            }

            foreach (var c in cerere.Cantitati)
                db.Cantitati.Add(new Cantitate { ActiuneId = actiuneId, MaterialId = c.MaterialId, Kg = c.Kg });

            // întâi înscrierile, altfel triggerele refuză recunoașterea (doar VALIDAT)
            // și trecerea acțiunii în VALIDATA
            await db.SaveChangesAsync(ct);

            // recunoașterile se salvează înainte de gamificare, ca insigna „Apreciat” să le vadă;
            // boost-ul nu se aplică participării la care a fost primit (CelMaiVechiBoostDisponibil)
            foreach (var r in cerere.Recunoasteri)
            {
                var inscriere = inscrieri.Single(i => i.Id == r.InscriereId);
                db.Recunoasteri.Add(new Recunoastere
                {
                    InscriereId = inscriere.Id,
                    VoluntarId = inscriere.VoluntarId,
                    Mesaj = string.IsNullOrWhiteSpace(r.Mesaj) ? null : r.Mesaj.Trim(),
                    Procent = ProcentBoost,
                    AcordataLa = acum,
                    ExpiraLa = acum.AddDays(ZileValabilitateBoost)
                });

                db.Notificari.Add(new Notificare
                {
                    UtilizatorId = inscriere.VoluntarId,
                    Tip = TipNotificare.RecunoasterePrimita,
                    Mesaj = $"Ai primit o recunoaștere pentru „{actiune.Titlu}”: boost +{ProcentBoost}% XP " +
                            $"la următoarea acțiune, valabil până pe {acum.AddDays(ZileValabilitateBoost):dd.MM.yyyy}.",
                    Link = "/containerul-meu",
                    CreataLa = acum
                });
            }

            if (cerere.Recunoasteri.Count > 0)
                await db.SaveChangesAsync(ct);

            await gamificare.AplicaValidareAsync(actiuneId, ct);

            var prezenti = cerere.Decizii.Count(d => d.Prezent);
            var absenti = cerere.Decizii.Count - prezenti;
            var statusAnterior = actiune.Status;

            actiune.Status = StatusActiune.VALIDATA;
            actiune.ValidataLa = acum;

            // autorul din jurnal e cel care a validat: coordonatorul sau administratorul (E11)
            db.Jurnalizeaza(utilizatorId,
                esteAdmin ? OperatiiAudit.ValidareActiuneAdmin : OperatiiAudit.ValidareActiune,
                EntitatiAudit.Actiune, actiuneId,
                new
                {
                    prezenti,
                    absenti,
                    recunoasteri = cerere.Recunoasteri.Count,
                    statusAnterior = statusAnterior.ToString()
                });

            // coordonatorul află că administratorul i-a validat acțiunea
            if (esteAdmin)
            {
                db.Notificari.Add(new Notificare
                {
                    UtilizatorId = actiune.CoordonatorId,
                    Tip = TipNotificare.ActiuneValidata,
                    Mesaj = $"Administratorul a validat acțiunea „{actiune.Titlu}”.",
                    Link = "/coordonator",
                    CreataLa = acum
                });
            }

            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);

            return RezultatActiune<RaspunsValidare>.Ok(new RaspunsValidare
            {
                ActiuneId = actiuneId,
                Status = StatusActiune.VALIDATA.ToString(),
                Prezenti = prezenti,
                Absenti = absenti,
                Recunoasteri = cerere.Recunoasteri.Count
            });
        });
    }

    // null = poate valida; altfel mesajul, și dacă e o problemă de drepturi (403) sau de stare (409)
    private static (string Mesaj, bool Interzis)? MotivBlocare(Actiune a, Guid utilizatorId, bool esteAdmin, DateTime acum)
    {
        if (a.Status == StatusActiune.VALIDATA)
            return ("Acțiunea a fost deja validată.", false);

        if (esteAdmin)
        {
            return a.Status == StatusActiune.NEVALIDATA
                ? null
                : ("Administratorul validează doar acțiunile nevalidate de coordonator în termen.", false);
        }

        if (a.CoordonatorId != utilizatorId)
            return ("Nu poți valida acțiunea altui coordonator.", true);

        // al doilea caz acoperă intervalul până rulează jobul care o mută în NEVALIDATA
        if (a.Status == StatusActiune.NEVALIDATA
            || (a.Status == StatusActiune.DESFASURATA && acum > a.Sfarsit.LaUtc().AddDays(ZileValidareCoordonator)))
            return ($"Au trecut cele {ZileValidareCoordonator} zile de validare; acțiunea o validează administratorul.", false);

        if (a.Status != StatusActiune.DESFASURATA)
            return ("Acțiunea poate fi validată doar după ce s-a desfășurat.", false);

        return null;
    }

    private static decimal Durata(Actiune a) =>
        Math.Round((decimal)(a.Sfarsit - a.Inceput).TotalHours, 2);

    private static Dictionary<string, string[]> Valideaza(
        ValidareRequest c, List<Inscriere> inscrieri, decimal durata, List<int> materialeActiune, bool esteAdmin)
    {
        var erori = new Dictionary<string, string[]>();

        var ids = c.Decizii.Select(d => d.InscriereId).ToList();
        var completa = ids.Count == ids.Distinct().Count()
                       && ids.Count == inscrieri.Count
                       && inscrieri.All(i => ids.Contains(i.Id));

        if (!completa)
        {
            erori["decizii"] = ["Fiecare voluntar înscris trebuie să aibă o decizie (prezent sau absent)."];
        }
        else
        {
            var mesaje = new List<string>();
            foreach (var d in c.Decizii.Where(d => d.Prezent))
            {
                if (d.Ore is null or <= 0)
                    mesaje.Add("Orele unui voluntar prezent trebuie să fie mai mari ca 0.");
                else if (d.Ore > durata)
                    mesaje.Add($"Orele nu pot depăși durata acțiunii ({durata} ore).");
                else if (d.Ore != Math.Round(d.Ore.Value, 1))
                    mesaje.Add("Orele se dau cu cel mult o zecimală.");
            }

            if (mesaje.Count > 0)
                erori["decizii"] = mesaje.Distinct().ToArray();
        }

        var materialeCerute = c.Cantitati.Select(x => x.MaterialId).ToList();
        if (materialeCerute.Count != materialeCerute.Distinct().Count()
            || materialeCerute.Any(m => !materialeActiune.Contains(m)))
            erori["cantitati"] = ["Cantitățile se pot completa o singură dată, doar pentru materialele acțiunii."];
        else if (c.Cantitati.Any(x => x.Kg < 0 || x.Kg > 99999))
            erori["cantitati"] = ["Cantitățile trebuie să fie între 0 și 99999 kg."];

        if (c.Recunoasteri.Count > 0)
        {
            var prezenti = c.Decizii.Where(d => d.Prezent).Select(d => d.InscriereId).ToHashSet();
            var alese = c.Recunoasteri.Select(r => r.InscriereId).ToList();

            if (esteAdmin)
                erori["recunoasteri"] = ["Recunoașterea o acordă doar coordonatorul acțiunii."];
            else if (alese.Count > MaxRecunoasteriPeActiune)
                erori["recunoasteri"] = [$"Poți acorda cel mult {MaxRecunoasteriPeActiune} recunoașteri pe acțiune."];
            else if (alese.Count != alese.Distinct().Count() || alese.Any(id => !prezenti.Contains(id)))
                erori["recunoasteri"] = ["Recunoașterea se acordă o singură dată, doar unui voluntar prezent."];
            else if (c.Recunoasteri.Any(r => r.Mesaj is { Length: > 200 }))
                erori["recunoasteri"] = ["Mesajul recunoașterii are cel mult 200 de caractere."];
        }

        return erori;
    }
}
