using GreenLoot.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GreenLoot.Api.Controllers;

// Verificarea de stare folosită de deployment (docker healthcheck, balancer):
//   GET /api/health           -> 200 {"status":"ok"} dacă procesul răspunde
//   GET /api/health?complet=true -> rulează în plus SELECT 1 pe baza de date; 503 dacă nu răspunde
[ApiController]
[Route("api/health")]
[AllowAnonymous]
public class HealthController : ControllerBase
{
    // verificarea completă trebuie să răspundă repede: cel mult 5 s, indiferent de reîncercările
    // strategiei EF, ca balancerul să nu țină cererea deschisă
    private static readonly TimeSpan LimitaVerificare = TimeSpan.FromSeconds(5);

    private readonly IServiceProvider _servicii;
    private readonly ILogger<HealthController> _log;

    public HealthController(IServiceProvider servicii, ILogger<HealthController> log)
    {
        _servicii = servicii;
        _log = log;
    }

    [HttpGet]
    public async Task<IActionResult> Get([FromQuery(Name = "complet")] bool complet = false, CancellationToken ct = default)
    {
        // sonda simplă nu atinge baza de date: procesul răspunde cât timp cererea ajunge aici
        if (!complet)
        {
            return Ok(new { status = "ok" });
        }

        using var anulare = CancellationTokenSource.CreateLinkedTokenSource(ct);
        anulare.CancelAfter(LimitaVerificare);

        try
        {
            // contextul se cere abia la verificarea completă
            var db = _servicii.GetRequiredService<GreenLootDbContext>();
            await db.Database.ExecuteSqlRawAsync("SELECT 1", anulare.Token);
            return Ok(new { status = "ok" });
        }
        catch (Exception ex)
        {
            _log.LogWarning(ex, "Verificarea completă a stării a eșuat: baza de date nu răspunde");
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new
            {
                status = "eroare",
                detaliu = "Baza de date nu răspunde."
            });
        }
    }
}
