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
        // paginarea are limite (SEC-19); serviciul le verifică și el, cu aceleași numere
        if (filtru.Pagina < LimitePaginare.PaginaMinima || filtru.Pagina > LimitePaginare.PaginaMaxima)
            return Problem(
                detail: $"Pagina trebuie să fie între {LimitePaginare.PaginaMinima} și {LimitePaginare.PaginaMaxima}.",
                statusCode: StatusCodes.Status400BadRequest);

        if (filtru.DimensiunePagina < LimitePaginare.DimensiuneMinima || filtru.DimensiunePagina > LimitePaginare.DimensiuneMaxima)
            return Problem(
                detail: $"Dimensiunea paginii trebuie să fie între {LimitePaginare.DimensiuneMinima} și {LimitePaginare.DimensiuneMaxima}.",
                statusCode: StatusCodes.Status400BadRequest);

        if (filtru.DataDe > filtru.DataPana)
            return Problem(detail: "Data de început nu poate fi după data de sfârșit.", statusCode: StatusCodes.Status400BadRequest);

        filtru.Ordonare = string.IsNullOrWhiteSpace(filtru.Ordonare) ? null : filtru.Ordonare.Trim().ToLowerInvariant();
        if (filtru.Ordonare is not null && !OrdonareActiuni.Toate.Contains(filtru.Ordonare))
            return Problem(detail: "Ordonarea poate fi: relevanta, data, apropiere sau scor.", statusCode: StatusCodes.Status400BadRequest);

        // apropierea se calculează față de orașul din contul utilizatorului logat, oricare ar fi rolul
        Guid? utilizatorId = User.Identity?.IsAuthenticated == true ? User.UtilizatorId() : null;
        return Ok(await actiuni.ListaAsync(filtru, utilizatorId, ct));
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