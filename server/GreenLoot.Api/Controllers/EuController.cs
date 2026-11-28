using GreenLoot.Api.Extensions;
using GreenLoot.Application.Inscrieri;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLoot.Api.Controllers;

[ApiController]
[Route("api/eu")]
[Authorize(Roles = "VOLUNTAR")]
public class EuController(IInscrieriService inscrieri) : ControllerBase
{
    [HttpGet("inscrieri")]
    public async Task<IActionResult> ListaInscrieri(CancellationToken ct) =>
        Ok(await inscrieri.ActiunileMeleAsync(User.UtilizatorId(), ct));
}