using GreenLoot.Api.Extensions;
using GreenLoot.Application.PanouCoordonator;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLoot.Api.Controllers;

[ApiController]
[Route("api/coordonator")]
[Authorize(Roles = "COORDONATOR")]
public class CoordonatorController(IPanouCoordonatorService panou) : ControllerBase
{
    [HttpGet("actiuni")]
    public async Task<IActionResult> Actiuni(CancellationToken ct) =>
        Ok(await panou.ActiunileAsync(User.UtilizatorId(), ct));

    [HttpGet("scor")]
    public async Task<IActionResult> Scor(CancellationToken ct) =>
        Ok(await panou.ScorAsync(User.UtilizatorId(), ct));
}
