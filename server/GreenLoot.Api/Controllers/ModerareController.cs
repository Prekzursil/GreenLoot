using GreenLoot.Api.Extensions;
using GreenLoot.Application.Moderare;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLoot.Api.Controllers;

[ApiController]
[Route("api/admin")]
[Authorize(Roles = "ADMIN")]
public class ModerareController(IModerareService moderare) : ControllerBase
{
    [HttpGet("cereri-coordonator")]
    public async Task<IActionResult> CereriCoordonator(CancellationToken ct) =>
        Ok(await moderare.CereriCoordonatorAsync(ct));

    [HttpPost("cereri-coordonator/{utilizatorId:guid}/aprobare")]
    public async Task<IActionResult> AprobaCoordonator(Guid utilizatorId, CancellationToken ct) =>
        Raspuns(await moderare.AprobaCoordonatorAsync(utilizatorId, User.UtilizatorId(), ct));

    [HttpPost("cereri-coordonator/{utilizatorId:guid}/respingere")]
    public async Task<IActionResult> RespingeCoordonator(Guid utilizatorId, RespingereRequest cerere, CancellationToken ct) =>
        Raspuns(await moderare.RespingeCoordonatorAsync(utilizatorId, User.UtilizatorId(), cerere.Motiv, ct));

    [HttpGet("actiuni-propuse")]
    public async Task<IActionResult> ActiuniPropuse(CancellationToken ct) =>
        Ok(await moderare.ActiuniPropuseAsync(ct));

    [HttpPost("actiuni/{id:guid}/aprobare")]
    public async Task<IActionResult> AprobaActiune(Guid id, CancellationToken ct) =>
        Raspuns(await moderare.AprobaActiuneAsync(id, User.UtilizatorId(), ct));

    [HttpPost("actiuni/{id:guid}/respingere")]
    public async Task<IActionResult> RespingeActiune(Guid id, RespingereRequest cerere, CancellationToken ct) =>
        Raspuns(await moderare.RespingeActiuneAsync(id, User.UtilizatorId(), cerere.Motiv, ct));

    [HttpGet("actiuni-nevalidate")]
    public async Task<IActionResult> ActiuniNevalidate(CancellationToken ct) =>
        Ok(await moderare.ActiuniNevalidateAsync(ct));

    // regulile de afaceri aruncate de serviciu (EroareRegulaAfaceri) ajung la handlerul global de excepții
    private IActionResult Raspuns(RezultatModerare r) => r.Tip switch
    {
        TipRezultatModerare.Ok => Ok(new { mesaj = r.Mesaj }),
        TipRezultatModerare.Negasit => Problem(detail: r.Mesaj, statusCode: StatusCodes.Status404NotFound),
        _ => Problem(detail: r.Mesaj, statusCode: StatusCodes.Status409Conflict)
    };
}
