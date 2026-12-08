using GreenLoot.Application.Institutii;
using Microsoft.AspNetCore.Mvc;

namespace GreenLoot.Api.Controllers;

[ApiController]
[Route("api/institutii")]
public class InstitutiiController(IInstitutiiService institutii) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get(CancellationToken ct) => Ok(await institutii.ToateAsync(ct));
}
