using GreenLoot.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GreenLoot.Api.Controllers;

// Endpoint de test: arată că API-ul citește din MySQL.
// Mai târziu, controllerele vor apela servicii din GreenLoot.Application, nu direct DbContext-ul.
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
            .OrderBy(r => r.Id)
            .Select(r => new
            {
                r.Id,
                r.Nume,
                Orase = r.Orase.OrderBy(o => o.Nume).Select(o => o.Nume).ToList()
            })
            .ToListAsync();

        return Ok(regiuni);
    }
}
