using GreenLoot.Application.Actiuni;
using Microsoft.AspNetCore.Mvc;

namespace GreenLoot.Api.Controllers;

[ApiController]
[Route("api/harta")]
public class HartaController(IActiuniService actiuni) : ControllerBase
{
    // aceleași filtre ca GET /api/actiuni, fără paginare
    [HttpGet("actiuni")]
    public async Task<IActionResult> Actiuni([FromQuery] ActiuniFiltru filtru, CancellationToken ct)
    {
        if (filtru.DataDe > filtru.DataPana)
            return Problem(detail: "Data de început nu poate fi după data de sfârșit.", statusCode: StatusCodes.Status400BadRequest);

        return Ok(await actiuni.HartaAsync(filtru, ct));
    }
}
