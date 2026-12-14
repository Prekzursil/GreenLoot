using GreenLoot.Application.Auth;
using GreenLoot.Application.Common;
using GreenLoot.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace GreenLoot.Application.Clasamente;

public class ClasamenteService(IGreenLootDbContext db, IConturiService conturi) : IClasamenteService
{
    private const int ZileClasament = 30;

    public async Task<IReadOnlyList<RegiuneClasamentDto>> RegiuniAsync(Guid voluntarId, CancellationToken ct = default)
    {
        var active = (await db.Regiuni
                .AsNoTracking()
                .Where(r => r.Activa)
                .Select(r => r.Id)
                .ToListAsync(ct))
            .ToHashSet();

        var randuri = await db.ClasamentRegiuni.AsNoTracking().ToListAsync(ct);

        var deLa = DateTime.UtcNow.AddDays(-ZileClasament);
        var actiuni30Zile = await db.Actiuni
            .AsNoTracking()
            .Where(a => a.Status == StatusActiune.VALIDATA && a.ValidataLa >= deLa)
            .GroupBy(a => a.Oras.RegiuneId)
            .Select(g => new { RegiuneId = g.Key, Numar = g.Count() })
            .ToDictionaryAsync(x => x.RegiuneId, x => x.Numar, ct);

        var regiuneaMea = await RegiuneaVoluntaruluiAsync(voluntarId, ct);

        return randuri
            .Where(r => active.Contains(r.RegiuneId))
            .OrderBy(r => r.RegiuneId)
            .Select(r => new RegiuneClasamentDto
            {
                RegiuneId = r.RegiuneId,
                Nume = r.Nume,
                EsteRegiuneaMea = r.RegiuneId == regiuneaMea,
                Scor = r.Scor,
                Xp30Zile = r.Xp30Zile,
                Voluntari30Zile = r.Voluntari30Zile,
                Actiuni30Zile = actiuni30Zile.GetValueOrDefault(r.RegiuneId),
                ObiectivKgAnual = r.ObiectivKgAnual,
                Kg12Luni = r.Kg12Luni,
                Actiuni12Luni = r.Actiuni12Luni,
                Voluntari12Luni = r.Voluntari12Luni,
                Procent = r.Procent
            })
            .ToList();
    }

    private async Task<int?> RegiuneaVoluntaruluiAsync(Guid voluntarId, CancellationToken ct)
    {
        var date = await conturi.DateConturiAsync([voluntarId], ct);
        if (!date.TryGetValue(voluntarId, out var cont))
        {
            return null;
        }

        return await db.Orase
            .AsNoTracking()
            .Where(o => o.Id == cont.OrasId)
            .Select(o => (int?)o.RegiuneId)
            .FirstOrDefaultAsync(ct);
    }
}
