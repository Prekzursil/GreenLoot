using GreenLoot.Api.Extensions;
using GreenLoot.Application.Notificari;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLoot.Api.Controllers;

// Clopoțelul din meniu (CF-V10, CF-C08): pentru orice utilizator autentificat
[ApiController]
[Route("api/eu/notificari")]
[Authorize]
public class NotificariController(INotificariService notificari) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Lista([FromQuery] int max = 20, CancellationToken ct = default) =>
        Ok(await notificari.ListaAsync(User.UtilizatorId(), max, ct));

    [HttpGet("necitite")]
    public async Task<IActionResult> Necitite(CancellationToken ct) =>
        Ok(new { necitite = await notificari.NecititeAsync(User.UtilizatorId(), ct) });

    [HttpPost("{id:long}/citita")]
    public async Task<IActionResult> MarcheazaCitita(long id, CancellationToken ct) =>
        await notificari.MarcheazaCititaAsync(User.UtilizatorId(), id, ct)
            ? NoContent()
            : Problem(detail: "Notificarea nu există.", statusCode: StatusCodes.Status404NotFound);

    [HttpPost("citite")]
    public async Task<IActionResult> MarcheazaToateCitite(CancellationToken ct)
    {
        await notificari.MarcheazaToateCititeAsync(User.UtilizatorId(), ct);
        return NoContent();
    }
}
