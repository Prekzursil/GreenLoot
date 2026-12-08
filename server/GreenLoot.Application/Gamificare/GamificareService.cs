using GreenLoot.Application.Auth;
using GreenLoot.Application.Common;
using GreenLoot.Domain.Entities;
using GreenLoot.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace GreenLoot.Application.Gamificare;

// Motorul de gamificare (raport, 3.5.4 și 8.2). Contractul e în IGamificareService:
// rulează în tranzacția validării, după ce înscrierile sunt VALIDAT / ABSENT și salvate,
// doar adaugă tranzacții în DbContext și nu apelează SaveChanges.
public class GamificareService(IGreenLootDbContext db, IConturiService conturi) : IGamificareService
{
    public async Task AplicaValidareAsync(Guid actiuneId, CancellationToken ct = default)
    {
        var actiune = await db.Actiuni
            .AsNoTracking()
            .Where(a => a.Id == actiuneId)
            .Select(a => new { a.Id, a.OrasId, a.Inceput, a.Sfarsit })
            .SingleOrDefaultAsync(ct)
            ?? throw new InvalidOperationException("Acțiunea nu există.");

        var validate = await db.Inscrieri
            .AsNoTracking()
            .Where(i => i.ActiuneId == actiuneId && i.Status == StatusInscriere.VALIDAT)
            .Select(i => new { i.Id, i.VoluntarId, i.OreValidate })
            .ToListAsync(ct);

        // ABSENT nu primește XP (E8); fiabilitatea se calculează din istoric, la citire
        if (validate.Count == 0)
        {
            return;
        }

        var iduriInscrieri = validate.Select(i => i.Id).ToList();
        // EF.Constant generează un IN (...) simplu, ca în ConturiService.DateConturiAsync
        if (await db.TranzactiiPuncte.AnyAsync(t => EF.Constant(iduriInscrieri).Contains(t.InscriereId), ct))
        {
            throw new InvalidOperationException("Punctele pentru această acțiune au fost deja acordate.");
        }

        var p = await Parametri.IncarcaAsync(db, ct);

        // profilurile rămân blocate până la commit: două validări simultane pentru același voluntar
        // nu pot depăși împreună plafonul zilnic. Ordinea fixă evită blocajele reciproce.
        var iduriVoluntari = validate.Select(i => i.VoluntarId).Distinct().OrderBy(id => id).ToList();
        foreach (var id in iduriVoluntari)
        {
            await db.ProfiluriVoluntar
                .FromSql($"SELECT * FROM profil_voluntar WHERE utilizator_id = {id} FOR UPDATE")
                .ToListAsync(ct);
        }

        var conturiVoluntari = await conturi.DateConturiAsync(iduriVoluntari, ct);

        var totalKg = await db.Cantitati
            .Where(c => c.ActiuneId == actiuneId)
            .SumAsync(c => (decimal?)c.Kg, ct) ?? 0m;
        var kgPeParticipant = totalKg / validate.Count;

        var durataOre = (decimal)(actiune.Sfarsit - actiune.Inceput).TotalHours;
        var luna = Luna(actiune.Inceput);
        var ziInceput = actiune.Inceput.Date;
        var ziSfarsit = ziInceput.AddDays(1);
        var acum = DateTime.UtcNow;

        foreach (var inscriere in validate)
        {
            var v = inscriere.VoluntarId;

            // lunile cu participări validate (inclusiv aceasta), pentru seria lunară
            var inceputuri = await db.Inscrieri
                .Where(i => i.VoluntarId == v && i.Status == StatusInscriere.VALIDAT)
                .Select(i => i.Actiune.Inceput)
                .ToListAsync(ct);
            var serie = SerieLunara.PanaLa(inceputuri.Select(Luna), luna);

            var altele = await db.Inscrieri
                .CountAsync(i => i.VoluntarId == v && i.Status == StatusInscriere.VALIDAT && i.Id != inscriere.Id, ct);

            var xpZi = await db.TranzactiiPuncte
                .Where(t => t.UtilizatorId == v
                            && t.Moneda == MonedaPuncte.XP
                            && t.Inscriere.Actiune.Inceput >= ziInceput
                            && t.Inscriere.Actiune.Inceput < ziSfarsit)
                .SumAsync(t => (int?)t.Valoare, ct) ?? 0;

            var altOras = conturiVoluntari.TryGetValue(v, out var cont) && cont.OrasId != actiune.OrasId;

            var rezultat = CalculXp.Calculeaza(new IntrareCalcul(
                OreValidate: inscriere.OreValidate ?? 0m,
                DurataOre: durataOre,
                Serie: serie,
                PrimaParticipare: altele == 0,
                AltOras: altOras,
                KgPeParticipant: kgPeParticipant,
                XpDejaInZi: xpZi), p);

            foreach (var (motiv, xp) in rezultat.Xp)
            {
                db.TranzactiiPuncte.Add(new TranzactiePuncte
                {
                    UtilizatorId = v,
                    InscriereId = inscriere.Id,
                    Moneda = MonedaPuncte.XP,
                    Valoare = xp,
                    Motiv = motiv,
                    CreataLa = acum
                });
            }

            if (rezultat.Frunze > 0)
            {
                db.TranzactiiPuncte.Add(new TranzactiePuncte
                {
                    UtilizatorId = v,
                    InscriereId = inscriere.Id,
                    Moneda = MonedaPuncte.FRUNZE,
                    Valoare = rezultat.Frunze,
                    Motiv = MotivTranzactie.PARTICIPARE,
                    CreataLa = acum
                });
            }
        }
    }

    // prima zi a lunii (UTC)
    private static DateTime Luna(DateTime data) => new(data.Year, data.Month, 1, 0, 0, 0, DateTimeKind.Utc);
}

// Seria lunară: luni consecutive cu participare validată (raport, 3.5.4, ActualizeazaSeria).
// Se calculează din istoric, deci rămâne corectă și când validările vin în altă ordine decât acțiunile.
public static class SerieLunara
{
    // seria care se termină în luna dată (inclusiv)
    public static int PanaLa(IEnumerable<DateTime> luni, DateTime luna)
    {
        var set = luni.Select(l => (l.Year, l.Month)).ToHashSet();
        var serie = 0;
        var curenta = luna;
        while (set.Contains((curenta.Year, curenta.Month)))
        {
            serie++;
            curenta = curenta.AddMonths(-1);
        }

        return serie;
    }

    // seria „vie” azi: cea care se termină în luna curentă sau în luna trecută, altfel 0
    public static int Actuala(IEnumerable<DateTime> luni, DateTime azi)
    {
        var lista = luni.ToList();
        var lunaCurenta = new DateTime(azi.Year, azi.Month, 1);
        var serie = PanaLa(lista, lunaCurenta);
        return serie > 0 ? serie : PanaLa(lista, lunaCurenta.AddMonths(-1));
    }
}
