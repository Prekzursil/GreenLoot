using GreenLoot.Api.Extensions;
using GreenLoot.Application.Progres;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLoot.Api.Controllers;

// W04 „Containerul meu”: progresul voluntarului logat. Id-ul vine doar din token,
// deci fiecare voluntar își vede doar progresul lui.
[ApiController]
[Route("api/eu/progres")]
[Authorize(Roles = "VOLUNTAR")]
public class ProgresController(IProgresService progres) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get(CancellationToken ct) =>
        Ok(await progres.ProgresAsync(User.UtilizatorId(), ct));
}
