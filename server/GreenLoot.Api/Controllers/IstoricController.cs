using GreenLoot.Api.Extensions;
using GreenLoot.Application.Istoric;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLoot.Api.Controllers;

// istoricul participărilor (CF-V17) și boost-urile disponibile (CF-C12) ale voluntarului logat
[ApiController]
[Route("api/eu")]
[Authorize(Roles = "VOLUNTAR")]
public class IstoricController(IIstoricService istoric) : ControllerBase
{
    [HttpGet("istoric")]
    public async Task<IActionResult> Istoric(CancellationToken ct) =>
        Ok(await istoric.IstoricAsync(User.UtilizatorId(), ct));

    [HttpGet("boost")]
    public async Task<IActionResult> Boost(CancellationToken ct) =>
        Ok(await istoric.BoosturiAsync(User.UtilizatorId(), ct));
}
