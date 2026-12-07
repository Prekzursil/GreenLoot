using GreenLoot.Application.Actiuni;
using Microsoft.AspNetCore.Mvc;

namespace GreenLoot.Api.Controllers;

// lista materialelor, pentru formularul de propunere (publică, ca lista de regiuni)
[ApiController]
[Route("api/materiale")]
public class MaterialeController(IActiuniCoordonatorService actiuni) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Lista(CancellationToken ct) =>
        Ok(await actiuni.MaterialeAsync(ct));
}