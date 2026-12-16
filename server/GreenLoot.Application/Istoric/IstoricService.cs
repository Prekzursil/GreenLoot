using GreenLoot.Application.Common;
using GreenLoot.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace GreenLoot.Application.Istoric;

public class IstoricService(IGreenLootDbContext db, FusOrar? fusOrar = null) : IIstoricService
{
    private readonly FusOrar fus = fusOrar ?? FusOrar.Prestabilit;

    private static readonly Dictionary<MotivTranzactie, string> EticheteMotiv = new()
    {
        [MotivTranzactie.PARTICIPARE] = "Participare",
        [MotivTranzactie.BONUS_PRIMA] = "Primul pas",
        [MotivTranzactie.BONUS_EXPLORATOR] = "Explorator",
        [MotivTranzactie.BONUS_IMPACT] = "Impact",
        [MotivTranzactie.BONUS_RECUNOASTERE] = "Boost de recunoaștere",
        [MotivTranzactie.BONUS_ECHIPA] = "Echipa Verde",
        [MotivTranzactie.BONUS_FOTO] = "Fotografii",
        [MotivTranzactie.FEEDBACK] = "Evaluare",
        [MotivTranzactie.ANULARE] = "Anulare"
    };

    public async Task<IstoricDto> IstoricAsync(Guid voluntarId, CancellationToken ct = default)
    {
        var participari = await db.Inscrieri
            .AsNoTracking()
            .Where(i => i.VoluntarId == voluntarId && i.Status == StatusInscriere.VALIDAT)
            .OrderByDescending(i => i.Actiune.Inceput)
            // la aceeași oră de început ordinea rămâne aceeași între două cereri (pagina și exportul CSV)
            .ThenByDescending(i => i.Id)
            .Select(i => new
            {
                InscriereId = i.Id,
                i.OreValidate,
                ActiuneId = i.Actiune.Id,
                i.Actiune.Slug,
                i.Actiune.Titlu,
                Oras = i.Actiune.Oras.Nume,
                Organizatie = i.Actiune.Coordonator.Institutie.Denumire,
                i.Actiune.Inceput,
                i.Actiune.Sfarsit
            })
            .ToListAsync(ct);

        // XP-ul și Frunzele vin din registrul de puncte, nu se stochează pe înscriere (raport, 6.6)
        var sume = await db.TranzactiiPuncte
            .AsNoTracking()
            .Where(t => t.UtilizatorId == voluntarId)
            .GroupBy(t => new { t.InscriereId, t.Moneda, t.Motiv })
            .Select(g => new { g.Key.InscriereId, g.Key.Moneda, g.Key.Motiv, Valoare = g.Sum(t => t.Valoare) })
            .ToListAsync(ct);

        var note = await db.Feedbackuri
            .AsNoTracking()
            .Where(f => f.Inscriere.VoluntarId == voluntarId)
            .ToDictionaryAsync(f => f.InscriereId, f => (int)f.Nota, ct);

        var rezultat = new IstoricDto();
        foreach (var p in participari)
        {
            var aleEi = sume.Where(s => s.InscriereId == p.InscriereId).ToList();
            var detalii = aleEi
                .Where(s => s.Moneda == MonedaPuncte.XP && s.Valoare != 0)
                .OrderBy(s => s.Motiv)
                .Select(s => new XpPeMotivDto
                {
                    Motiv = s.Motiv.ToString(),
                    Eticheta = EticheteMotiv.GetValueOrDefault(s.Motiv, s.Motiv.ToString()),
                    Xp = s.Valoare
                })
                .ToList();

            rezultat.Participari.Add(new ParticipareIstoricDto
            {
                ActiuneId = p.ActiuneId,
                Slug = p.Slug,
                Titlu = p.Titlu,
                Oras = p.Oras,
                Organizatie = p.Organizatie,
                Inceput = p.Inceput.LaUtc(),
                Sfarsit = p.Sfarsit.LaUtc(),
                Ore = p.OreValidate ?? 0,
                Xp = detalii.Sum(d => d.Xp),
                Frunze = aleEi.Where(s => s.Moneda == MonedaPuncte.FRUNZE).Sum(s => s.Valoare),
                Detalii = detalii,
                Nota = note.TryGetValue(p.InscriereId, out var nota) ? (int?)nota : null
            });
        }

        rezultat.NrParticipari = rezultat.Participari.Count;
        rezultat.OreTotal = rezultat.Participari.Sum(p => p.Ore);
        rezultat.XpTotal = rezultat.Participari.Sum(p => p.Xp);
        return rezultat;
    }

    // exportul CSV (CF-V17): aceleași rânduri, în aceeași ordine, ca la IstoricAsync; se generează la cerere
    public async Task<CsvIstoric.Rezultat> ExportCsvAsync(Guid voluntarId, CancellationToken ct = default) =>
        CsvIstoric.Scrie((await IstoricAsync(voluntarId, ct)).Participari, DateTime.UtcNow, fus);

    public async Task<IReadOnlyList<BoostDto>> BoosturiAsync(Guid voluntarId, CancellationToken ct = default)
    {
        var boosturi = await (
                from b in db.BoosturiDisponibile.AsNoTracking()
                join r in db.Recunoasteri.AsNoTracking() on b.RecunoastereId equals r.Id
                where b.VoluntarId == voluntarId
                orderby b.AcordataLa, b.RecunoastereId
                select new
                {
                    b.Procent,
                    b.AcordataLa,
                    b.ExpiraLa,
                    Actiune = r.Inscriere.Actiune.Titlu,
                    r.Inscriere.Actiune.Slug,
                    r.Mesaj
                })
            .ToListAsync(ct);

        return boosturi
            .Select(b => new BoostDto
            {
                Procent = b.Procent,
                AcordataLa = b.AcordataLa.LaUtc(),
                ExpiraLa = b.ExpiraLa.LaUtc(),
                Actiune = b.Actiune,
                Slug = b.Slug,
                Mesaj = string.IsNullOrWhiteSpace(b.Mesaj) ? null : b.Mesaj
            })
            .ToList();
    }
}
