using GreenLoot.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GreenLoot.Api.Controllers;



[ApiController]
[Route("api/regiuni")]
public class RegiuniController : ControllerBase
{
    private readonly GreenLootDbContext _db;

    public RegiuniController(GreenLootDbContext db)
    {
        _db = db;
    }

    [HttpGet]
    public async Task<IActionResult> Get()
    {
        var regiuni = await _db.Regiuni
            .Where(r => r.Activa)
            .OrderBy(r => r.Id)
            .Select(r => new
            {
                r.Id,
                r.Nume,
                Orase = r.Orase
                    .OrderBy(o => o.Nume)
                    .Select(o => new { o.Id, o.Nume })
                    .ToList()
            })
            .ToListAsync();

        return Ok(regiuni);
    }
}
