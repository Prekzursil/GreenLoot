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
    Task<RezultatActiune<ListaValidareDto>> ListaAsync(Guid coordonatorId, Guid actiuneId, CancellationToken ct);
    Task<RezultatActiune<RaspunsValidare>> ValideazaAsync(
        Guid coordonatorId, Guid actiuneId, ValidareRequest cerere, CancellationToken ct);
}

public class ValidareService(
    IGreenLootDbContext db,
    IGamificareService gamificare,
    IDateVoluntari voluntari) : IValidareService
{
    public async Task<RezultatActiune<ListaValidareDto>> ListaAsync(
        Guid coordonatorId, Guid actiuneId, CancellationToken ct)
    {
        var actiune = await db.Actiuni.AsNoTracking()
            .Include(a => a.Materiale).ThenInclude(m => m.Material)
            .SingleOrDefaultAsync(a => a.Id == actiuneId, ct);

        if (actiune is null)
            return RezultatActiune<ListaValidareDto>.Negasita();

        if (actiune.CoordonatorId != coordonatorId)
            return RezultatActiune<ListaValidareDto>.Interzis("Nu poți vedea înscrișii acțiunii altui coordonator.");

        var inscrieri = await db.Inscrieri.AsNoTracking()
            .Where(i => i.ActiuneId == actiuneId && (i.Status == StatusInscriere.INSCRIS || i.Status == StatusInscriere.PREZENT_NEVALIDAT))
            .Select(i => new { i.Id, i.VoluntarId })
            .ToListAsync(ct);

        var date = await voluntari.DupaIdAsync(inscrieri.Select(i => i.VoluntarId), ct);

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
                .ToList()
        };

        return RezultatActiune<ListaValidareDto>.Ok(lista);
    }

    public async Task<RezultatActiune<RaspunsValidare>> ValideazaAsync(
        Guid coordonatorId, Guid actiuneId, ValidareRequest cerere, CancellationToken ct)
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

            if (actiune.CoordonatorId != coordonatorId)
                return RezultatActiune<RaspunsValidare>.Interzis("Nu poți valida acțiunea altui coordonator.");

            if (actiune.Status == StatusActiune.VALIDATA)
                return RezultatActiune<RaspunsValidare>.Conflict("Acțiunea a fost deja validată.");

            if (actiune.Status == StatusActiune.NEVALIDATA)
                return RezultatActiune<RaspunsValidare>.Conflict(
                    "Termenul de validare a trecut; acțiunea o validează administratorul.");

            if (actiune.Status != StatusActiune.DESFASURATA)
                return RezultatActiune<RaspunsValidare>.Conflict(
                    "Acțiunea poate fi validată doar după ce s-a desfășurat.");

            var inscrieri = await db.Inscrieri
                .Where(i => i.ActiuneId == actiuneId && (i.Status == StatusInscriere.INSCRIS || i.Status == StatusInscriere.PREZENT_NEVALIDAT))
                .ToListAsync(ct);

            var materialeActiune = await db.ActiuniMateriale
                .Where(m => m.ActiuneId == actiuneId)
                .Select(m => m.MaterialId)
                .ToListAsync(ct);

            var erori = Valideaza(cerere, inscrieri, Durata(actiune), materialeActiune);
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

            // întâi înscrierile, altfel triggerul refuză trecerea acțiunii în VALIDATA
            await db.SaveChangesAsync(ct);
            await gamificare.AplicaValidareAsync(actiuneId, ct);

            var prezenti = cerere.Decizii.Count(d => d.Prezent);
            var absenti = cerere.Decizii.Count - prezenti;

            actiune.Status = StatusActiune.VALIDATA;
            actiune.ValidataLa = DateTime.UtcNow;
            db.Jurnalizeaza(coordonatorId, OperatiiAudit.ValidareActiune, EntitatiAudit.Actiune,
                actiuneId, new { prezenti, absenti });

            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);

            return RezultatActiune<RaspunsValidare>.Ok(new RaspunsValidare
            {
                ActiuneId = actiuneId,
                Status = StatusActiune.VALIDATA.ToString(),
                Prezenti = prezenti,
                Absenti = absenti
            });
        });
    }

    private static decimal Durata(Actiune a) =>
        Math.Round((decimal)(a.Sfarsit - a.Inceput).TotalHours, 2);

    private static Dictionary<string, string[]> Valideaza(
        ValidareRequest c, List<Inscriere> inscrieri, decimal durata, List<int> materialeActiune)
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

        return erori;
    }
}