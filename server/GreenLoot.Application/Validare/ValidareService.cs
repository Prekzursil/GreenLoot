using GreenLoot.Application.Actiuni;
using GreenLoot.Application.Common;
using GreenLoot.Application.Gamificare;
using GreenLoot.Application.Notificari;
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
    IDateVoluntari voluntari,
    INotificariService notificari,
    FusOrar? fusOrar = null) : IValidareService
{
    private readonly FusOrar fus = fusOrar ?? FusOrar.Prestabilit;

    public const int ZileValidareCoordonator = 7;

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
        var p = await Parametri.IncarcaAsync(db, ct);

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
            MaxRecunoasteri = p.MaxRecunoasteriActiune
        };

        return RezultatActiune<ListaValidareDto>.Ok(lista);
    }

    public async Task<RezultatActiune<RaspunsValidare>> ValideazaAsync(
        Guid utilizatorId, bool esteAdmin, Guid actiuneId, ValidareRequest cerere, CancellationToken ct)
    {
        // listele lipsă din cerere (null în JSON) se tratează ca goale și în afara validării HTTP
        var decizii = cerere.Decizii ?? [];
        var cantitati = cerere.Cantitati ?? [];
        var recunoasteri = cerere.Recunoasteri ?? [];

        // Tranzactii.CuReincercareAsync: la o eroare trecătoare a MySQL totul se reia cu contextul curat,
        // deci înscrierile, cantitățile, recunoașterile și notificările din încercarea eșuată nu se dublează (CR-1.3)
        return await Tranzactii.CuReincercareAsync(db, async token =>
        {
            // 1. blochez acțiunea: jobul nu o poate muta în NEVALIDATA cât o validez
            var actiune = (await db.Actiuni
                    .FromSql($"SELECT * FROM actiune WHERE id = {actiuneId} FOR UPDATE")
                    .ToListAsync(token))
                .SingleOrDefault();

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

            // 2. înscrierile nedeclise, blocate și ele. Până aici s-au făcut numai citiri cu blocaj: imaginea
            //    datelor (REPEATABLE READ) se ia abia la prima citire obișnuită, de după blocaje, deci plafonul
            //    zilnic și bonusurile care se dau o singură dată se calculează din datele curente (SEC-16)
            var inscris = StatusInscriere.INSCRIS.ToString();
            var prezentNevalidat = StatusInscriere.PREZENT_NEVALIDAT.ToString();
            var inscrieri = await db.Inscrieri
                .FromSql($"SELECT * FROM inscriere WHERE actiune_id = {actiuneId} AND status IN ({inscris}, {prezentNevalidat}) FOR UPDATE")
                .ToListAsync(token);

            // 3. profilurile voluntarilor cu decizie, în ordinea id-ului (ordine fixă, fără blocaje reciproce)
            foreach (var voluntarId in inscrieri.Select(i => i.VoluntarId).Distinct().OrderBy(id => id))
            {
                await db.ProfiluriVoluntar
                    .FromSql($"SELECT * FROM profil_voluntar WHERE utilizator_id = {voluntarId} FOR UPDATE")
                    .ToListAsync(token);
            }

            var p = await Parametri.IncarcaAsync(db, token);

            var materialeActiune = await db.ActiuniMateriale
                .Where(m => m.ActiuneId == actiuneId)
                .Select(m => m.MaterialId)
                .ToListAsync(token);

            var erori = Valideaza(decizii, cantitati, recunoasteri, inscrieri, Durata(actiune), materialeActiune, esteAdmin, p);
            if (erori.Count > 0)
                return RezultatActiune<RaspunsValidare>.Invalid(erori);

            foreach (var decizie in decizii)
            {
                var inscriere = inscrieri.Single(i => i.Id == decizie.InscriereId);
                inscriere.Status = decizie.Prezent ? StatusInscriere.VALIDAT : StatusInscriere.ABSENT;
                inscriere.OreValidate = decizie.Prezent ? decizie.Ore : null;
            }

            foreach (var c in cantitati)
                db.Cantitati.Add(new Cantitate { ActiuneId = actiuneId, MaterialId = c.MaterialId, Kg = c.Kg });

            // întâi înscrierile, altfel triggerele refuză recunoașterea (doar VALIDAT)
            // și trecerea acțiunii în VALIDATA
            await db.SaveChangesAsync(token);

            // recunoașterile se salvează înainte de gamificare, ca insigna „Apreciat” să le vadă;
            // boost-ul nu se aplică participării la care a fost primit (CelMaiVechiBoostDisponibil).
            // Procentul și valabilitatea sunt cele din parametri, în momentul acordării (CR-1.2)
            foreach (var r in recunoasteri)
            {
                var inscriere = inscrieri.Single(i => i.Id == r.InscriereId);
                var expiraLa = acum.AddDays(p.BoostZile);
                db.Recunoasteri.Add(new Recunoastere
                {
                    InscriereId = inscriere.Id,
                    VoluntarId = inscriere.VoluntarId,
                    Mesaj = string.IsNullOrWhiteSpace(r.Mesaj) ? null : r.Mesaj.Trim(),
                    Procent = (short)p.BoostProcent,
                    AcordataLa = acum,
                    ExpiraLa = expiraLa
                });

                notificari.Adauga(inscriere.VoluntarId, TipuriNotificare.RecunoasterePrimita,
                    $"Ai primit o recunoaștere pentru „{actiune.Titlu}”: boost +{p.BoostProcent}% XP " +
                    $"la următoarea acțiune, valabil până pe {fus.InLocal(expiraLa):dd.MM.yyyy}.",
                    "/containerul-meu");
            }

            if (recunoasteri.Count > 0)
                await db.SaveChangesAsync(token);

            // punctele, sticlele, insignele și notificările pentru voluntarii prezenți, în aceeași tranzacție
            await gamificare.AplicaValidareAsync(actiuneId, token);

            var prezenti = decizii.Count(d => d.Prezent);
            var absenti = decizii.Count - prezenti;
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
                    recunoasteri = recunoasteri.Count,
                    statusAnterior = statusAnterior.ToString()
                });

            // coordonatorul află că administratorul i-a validat acțiunea
            if (esteAdmin)
            {
                notificari.Adauga(actiune.CoordonatorId, TipuriNotificare.ActiuneValidata,
                    $"Administratorul a validat acțiunea „{actiune.Titlu}”.", "/coordonator");
            }

            await db.SaveChangesAsync(token);

            return RezultatActiune<RaspunsValidare>.Ok(new RaspunsValidare
            {
                ActiuneId = actiuneId,
                Status = StatusActiune.VALIDATA.ToString(),
                Prezenti = prezenti,
                Absenti = absenti,
                Recunoasteri = recunoasteri.Count
            });
        }, ct);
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

    // verifică cererea cu datele blocate din baza de date: orele, kilogramele și recunoașterile
    private static Dictionary<string, string[]> Valideaza(
        List<DecizieInscriere> decizii, List<CantitateRequest> cantitati, List<RecunoastereRequest> recunoasteri,
        List<Inscriere> inscrieri, decimal durata, List<int> materialeActiune, bool esteAdmin, Parametri p)
    {
        var erori = new Dictionary<string, string[]>();

        var ids = decizii.Select(d => d.InscriereId).ToList();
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
            foreach (var d in decizii.Where(d => d.Prezent))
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

        var materialeCerute = cantitati.Select(x => x.MaterialId).ToList();
        if (materialeCerute.Count != materialeCerute.Distinct().Count()
            || materialeCerute.Any(m => !materialeActiune.Contains(m)))
            erori["cantitati"] = ["Cantitățile se pot completa o singură dată, doar pentru materialele acțiunii."];
        else if (cantitati.Any(x => x.Kg < 0 || x.Kg > 99999))
            erori["cantitati"] = ["Cantitățile trebuie să fie între 0 și 99999 kg."];

        if (recunoasteri.Count > 0)
        {
            var prezenti = decizii.Where(d => d.Prezent).Select(d => d.InscriereId).ToHashSet();
            var alese = recunoasteri.Select(r => r.InscriereId).ToList();

            if (esteAdmin)
                erori["recunoasteri"] = ["Recunoașterea o acordă doar coordonatorul acțiunii."];
            else if (alese.Count > p.MaxRecunoasteriActiune)
                erori["recunoasteri"] = [$"Poți acorda cel mult {p.MaxRecunoasteriActiune} recunoașteri pe acțiune."];
            else if (alese.Count != alese.Distinct().Count() || alese.Any(id => !prezenti.Contains(id)))
                erori["recunoasteri"] = ["Recunoașterea se acordă o singură dată, doar unui voluntar prezent."];
            else if (recunoasteri.Any(r => r.Mesaj is { Length: > 200 }))
                erori["recunoasteri"] = ["Mesajul recunoașterii are cel mult 200 de caractere."];
        }

        return erori;
    }
}
