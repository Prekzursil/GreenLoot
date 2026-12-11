using GreenLoot.Api.Extensions;
using GreenLoot.Application.Progres;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLoot.Api.Controllers;

// W04: insignele voluntarului logat (obținute și neobținute). Id-ul vine doar din token.
[ApiController]
[Route("api/eu/insigne")]
[Authorize(Roles = "VOLUNTAR")]
public class InsigneController(IProgresService progres) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get(CancellationToken ct) =>
        Ok(await progres.InsigneAsync(User.UtilizatorId(), ct));
}
