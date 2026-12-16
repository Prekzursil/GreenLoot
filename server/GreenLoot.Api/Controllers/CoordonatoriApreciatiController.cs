using GreenLoot.Api.Extensions;
using GreenLoot.Application.CoordonatoriApreciati;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLoot.Api.Controllers;

// W02 „Coordonatori apreciați în regiunea ta”: doar citire, pentru voluntarul logat. Id-ul vine din token.
[ApiController]
[Route("api/coordonatori-apreciati")]
[Authorize(Roles = "VOLUNTAR")]
public class CoordonatoriApreciatiController(ICoordonatoriApreciatiService apreciati) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get(CancellationToken ct) =>
        Ok(await apreciati.ApreciatiAsync(User.UtilizatorId(), ct));
}
