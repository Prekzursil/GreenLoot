using GreenLoot.Api.Extensions;
using GreenLoot.Application.Clasamente;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLoot.Api.Controllers;

[ApiController]
[Route("api/clasamente")]
[Authorize(Roles = "VOLUNTAR")]
public class ClasamenteController(IClasamenteService clasamente) : ControllerBase
{
    // butoaiele de pe hartă și clasamentul regiunilor
    [HttpGet("regiuni")]
    public async Task<IActionResult> Regiuni(CancellationToken ct) =>
        Ok(await clasamente.RegiuniAsync(User.UtilizatorId(), ct));
}
