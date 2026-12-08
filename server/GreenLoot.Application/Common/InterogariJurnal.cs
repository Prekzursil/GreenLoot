using System.Text.Json;
using Microsoft.EntityFrameworkCore;

namespace GreenLoot.Application.Common;

public static class InterogariJurnal
{
    // motivul din ultima intrare a fiecărei entități pentru operația dată (ex. motivul respingerii)
    public static async Task<IReadOnlyDictionary<string, string>> UltimeleMotiveAsync(this IGreenLootDbContext db,
        string operatie, IReadOnlyCollection<string> entitateIds, CancellationToken ct = default)
    {
        var rezultat = new Dictionary<string, string>();
        foreach (var intrare in await UltimeleIntrariAsync(db, operatie, entitateIds, ct))
        {
            var motiv = CitesteMotiv(intrare.Detalii);
            if (motiv is not null)
            {
                rezultat[intrare.EntitateId] = motiv;
            }
        }
        return rezultat;
    }

    public static async Task<IReadOnlyDictionary<string, DateTime>> UltimeleDateAsync(this IGreenLootDbContext db,
        string operatie, IReadOnlyCollection<string> entitateIds, CancellationToken ct = default) =>
        (await UltimeleIntrariAsync(db, operatie, entitateIds, ct))
            .ToDictionary(i => i.EntitateId, i => i.La.LaUtc());

    private static async Task<List<(string EntitateId, string Detalii, DateTime La)>> UltimeleIntrariAsync(
        IGreenLootDbContext db, string operatie, IReadOnlyCollection<string> entitateIds, CancellationToken ct)
    {
        if (entitateIds.Count == 0)
        {
            return [];
        }

        var lista = entitateIds.Distinct().ToArray();
        var intrari = await db.JurnalAudit
            .AsNoTracking()
            .Where(j => j.Operatie == operatie && EF.Constant(lista).Contains(j.EntitateId))
            .OrderByDescending(j => j.Id)
            .Select(j => new { j.EntitateId, j.Detalii, j.La })
            .ToListAsync(ct);

        return intrari
            .GroupBy(j => j.EntitateId)
            .Select(g => g.First())
            .Select(j => (j.EntitateId, j.Detalii, j.La))
            .ToList();
    }

    private static string? CitesteMotiv(string detalii)
    {
        try
        {
            using var json = JsonDocument.Parse(detalii);
            return json.RootElement.ValueKind == JsonValueKind.Object
                   && json.RootElement.TryGetProperty("motiv", out var motiv)
                   && motiv.ValueKind == JsonValueKind.String
                ? motiv.GetString()
                : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
