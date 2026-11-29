using GreenLoot.Application.Actiuni;
using Microsoft.AspNetCore.Mvc;
using GreenLoot.Api.Extensions;

namespace GreenLoot.Api.Controllers;

[ApiController]
[Route("api/actiuni")]
public class ActiuniController(IActiuniService actiuni) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Lista([FromQuery] ActiuniFiltru filtru, CancellationToken ct)
    {
        if (filtru.Pagina < 1)
            return Problem(detail: "Pagina trebuie să fie cel puțin 1.", statusCode: StatusCodes.Status400BadRequest);

        if (filtru.DimensiunePagina < 1 || filtru.DimensiunePagina > 50)
            return Problem(detail: "Dimensiunea paginii trebuie să fie între 1 și 50.", statusCode: StatusCodes.Status400BadRequest);

        if (filtru.DataDe > filtru.DataPana)
            return Problem(detail: "Data de început nu poate fi după data de sfârșit.", statusCode: StatusCodes.Status400BadRequest);

        return Ok(await actiuni.ListaAsync(filtru, ct));
    }

    [HttpGet("{slug}")]
    public async Task<IActionResult> Detalii(string slug, CancellationToken ct)
    {
        Guid? voluntarId = User.IsInRole("VOLUNTAR") ? User.UtilizatorId() : null;
        var rezultat = await actiuni.DetaliiAsync(slug, voluntarId, ct);

        return rezultat is null
            ? Problem(detail: "Acțiunea nu a fost găsită.", statusCode: StatusCodes.Status404NotFound)
            : Ok(rezultat);
    }
}