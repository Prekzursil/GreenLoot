using GreenLoot.Application.Validare;
using GreenLoot.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GreenLoot.Infrastructure.Identity;

public class DateVoluntariService(GreenLootDbContext db) : IDateVoluntari
{
    public async Task<Dictionary<Guid, DateVoluntar>> DupaIdAsync(IEnumerable<Guid> ids, CancellationToken ct)
    {
        var lista = ids.Distinct().ToList();

        return await db.Users.AsNoTracking()
            .Where(u => lista.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => new DateVoluntar(u.Nume, u.Prenume, u.Email ?? ""), ct);
    }
}