using GreenLoot.Domain.Entities.Vederi;
using GreenLoot.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace GreenLoot.Application.Common;

// Citirea rangului coordonatorilor din view-ul de scor (v_scor_coordonator). Rangul nu se stochează: pragurile le
// aplică view-ul, din parametru_gamificare, cu valorile din raport (80 pentru „Păzitor al pădurii”) când rândul
// lipsește; un coordonator fără rând în view e „Nou”. O singură implementare, pentru acțiunile coordonatorului
// (publicarea directă) și pentru lista administratorului.
public static class InterogariCoordonatori
{
    // rangul fiecărui coordonator dat; cine nu are rând în view lipsește din dicționar
    public static async Task<IReadOnlyDictionary<Guid, RangCoordonator>> RanguriAsync(
        this IGreenLootDbContext db, IReadOnlyCollection<Guid> coordonatoriIds, CancellationToken ct = default)
    {
        if (coordonatoriIds.Count == 0)
        {
            return new Dictionary<Guid, RangCoordonator>();
        }

        var lista = coordonatoriIds.Distinct().ToArray();
        var randuri = await db.ScoruriCoordonatori
            .AsNoTracking()
            .Where(x => EF.Constant(lista).Contains(x.CoordonatorId))
            .Select(x => new { x.CoordonatorId, Rang = (RangCoordonator?)x.Rang })
            .ToListAsync(ct);

        return randuri.Where(x => x.Rang is not null).ToDictionary(x => x.CoordonatorId, x => x.Rang!.Value);
    }

    // rangul unui coordonator, ca în panoul lui: „NOU” când nu are rând în view
    public static async Task<RangCoordonator> RangAsync(
        this IGreenLootDbContext db, Guid coordonatorId, CancellationToken ct = default) =>
        (await RanguriAsync(db, [coordonatorId], ct)).GetValueOrDefault(coordonatorId, RangCoordonator.NOU);

    // rangul dintr-o listă deja citită, ca text, tot cu „NOU” când rândul lipsește
    public static string CaText(IReadOnlyDictionary<Guid, RangCoordonator> ranguri, Guid coordonatorId) =>
        ranguri.GetValueOrDefault(coordonatorId, RangCoordonator.NOU).ToString();
}
