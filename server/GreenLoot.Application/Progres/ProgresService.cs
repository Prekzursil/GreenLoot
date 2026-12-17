using GreenLoot.Application.Auth;
using GreenLoot.Application.Common;
using GreenLoot.Application.Gamificare;
using GreenLoot.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace GreenLoot.Application.Progres;

// Progresul voluntarului, calculat la citire din registrul de puncte și din înscrieri
// (model normalizat, raport 6.6: XP, Frunze, nivel, serie și fiabilitate nu se stochează).
public class ProgresService(IGreenLootDbContext db, IConturiService conturi) : IProgresService
{
    private const int UltimeleParticipari = 5;

    public async Task<ProgresDto> ProgresAsync(Guid voluntarId, CancellationToken ct = default)
    {
        var p = await Parametri.IncarcaAsync(db, ct);

        var tranzactii = await db.TranzactiiPuncte
            .AsNoTracking()
            .Where(t => t.UtilizatorId == voluntarId)
            .Select(t => new
            {
                t.Moneda,
                t.Valoare,
                t.InscriereId,
                Actiune = t.Inscriere.Actiune.Titlu,
                Data = t.Inscriere.Actiune.Inceput
            })
            .ToListAsync(ct);

        var xp = tranzactii.Where(t => t.Moneda == MonedaPuncte.XP).Sum(t => t.Valoare);
        var frunze = tranzactii.Where(t => t.Moneda == MonedaPuncte.FRUNZE).Sum(t => t.Valoare);

        var niveluri = await db.Niveluri.AsNoTracking().OrderBy(n => n.XpMinim).ToListAsync(ct);
        var nivel = niveluri.LastOrDefault(n => n.XpMinim <= xp);
        var urmator = niveluri.FirstOrDefault(n => n.XpMinim > xp);

        var sticleTotal = Math.Max(frunze, 0);
        var capacitate = Math.Max(p.CapacitateContainer, 1);

        var ultimele = tranzactii
            .Where(t => t.Moneda == MonedaPuncte.FRUNZE)
            .GroupBy(t => new { t.InscriereId, t.Actiune, t.Data })
            .Select(g => new SticlePrimite
            {
                Actiune = g.Key.Actiune,
                Data = g.Key.Data.LaUtc(),
                Sticle = g.Sum(t => t.Valoare)
            })
            .Where(s => s.Sticle > 0)
            .OrderByDescending(s => s.Data)
            .Take(UltimeleParticipari)
            .ToList();

        // înscrierile validate, pentru serie
        var luniValidate = await db.Inscrieri
            .AsNoTracking()
            .Where(i => i.VoluntarId == voluntarId && i.Status == StatusInscriere.VALIDAT)
            .Select(i => i.Actiune.Inceput)
            .ToListAsync(ct);

        var acum = DateTime.UtcNow;
        var serie = SerieLunara.Actuala(luniValidate, acum);

        // R = (V + 1) / (V + A + 0,5·T + 1), pe ultimele 10 înscrieri încheiate (raport, 3.5.7), cu T =
        // retrageri cu mai puțin de 24 h înainte de început: aceeași implementare și aceleași filtre
        // ca la insigna „De încredere” (CR-1.7)
        var fiabilitate = await Fiabilitate.IndiceAsync(db, voluntarId, acum, ct);

        var cont = (await conturi.DateConturiAsync([voluntarId], ct)).GetValueOrDefault(voluntarId);

        var insigne = await db.InsigneObtinute
            .AsNoTracking()
            .Where(o => o.UtilizatorId == voluntarId && !o.Revocata)
            .OrderBy(o => o.ObtinutaLa)
            .Select(o => o.Insigna.Nume)
            .ToListAsync(ct);

        return new ProgresDto
        {
            Nume = cont?.Prenume ?? "",
            Nivel = nivel?.Id ?? 1,
            NumeNivel = nivel?.Nume ?? "",
            Xp = xp,
            XpNivelCurent = nivel?.XpMinim ?? 0,
            XpNivelUrmator = urmator?.XpMinim,
            Frunze = frunze,
            SticleTotal = sticleTotal,
            SticleInContainer = sticleTotal % capacitate,
            Capacitate = capacitate,
            GolitDe = sticleTotal / capacitate,
            SerieLuni = serie,
            Fiabilitate = Math.Round(fiabilitate, 3),
            UltimeleSticle = ultimele,
            Insigne = insigne
        };
    }

    public async Task<IReadOnlyList<InsignaDto>> InsigneAsync(Guid voluntarId, CancellationToken ct = default)
    {
        var obtinute = await db.InsigneObtinute
            .AsNoTracking()
            .Where(o => o.UtilizatorId == voluntarId && !o.Revocata)
            .ToDictionaryAsync(o => o.InsignaId, o => o.ObtinutaLa, ct);

        // doar insignele care se pot obține acum (EPIC 1); cele din EPIC 2 apar odată cu funcțiile lor
        var catalog = await db.Insigne
            .AsNoTracking()
            .Where(i => i.Epic == 1 && i.RolTinta == RolUtilizator.VOLUNTAR)
            .OrderBy(i => i.Id)
            .ToListAsync(ct);

        return catalog
            .Select(i => new InsignaDto
            {
                Cod = i.Cod,
                Nume = i.Nume,
                Descriere = i.Descriere,
                Element = i.ElementCopac,
                Obtinuta = obtinute.ContainsKey(i.Id),
                ObtinutaLa = obtinute.TryGetValue(i.Id, out var la) ? la.LaUtc() : null
            })
            // obținutele primele, în ordinea obținerii; apoi restul, în ordinea din catalog
            .OrderByDescending(i => i.Obtinuta)
            .ThenBy(i => i.ObtinutaLa)
            .ToList();
    }
}
