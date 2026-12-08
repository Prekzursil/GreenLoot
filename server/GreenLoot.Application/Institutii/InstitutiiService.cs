using GreenLoot.Application.Common;
using Microsoft.EntityFrameworkCore;

namespace GreenLoot.Application.Institutii;

public class InstitutiiService(IGreenLootDbContext db) : IInstitutiiService
{
    public async Task<IReadOnlyList<InstitutieDto>> ToateAsync(CancellationToken ct = default) =>
        await db.Institutii
            .AsNoTracking()
            .OrderBy(i => i.Denumire)
            .Select(i => new InstitutieDto(i.Id, i.Denumire))
            .ToListAsync(ct);
}
