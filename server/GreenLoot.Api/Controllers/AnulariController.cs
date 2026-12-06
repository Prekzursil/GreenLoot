using GreenLoot.Api.Extensions;
using GreenLoot.Application.PanouCoordonator;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLoot.Api.Controllers;

[ApiController]
[Route("api/actiuni/{id:guid}/anulare")]
[Authorize(Roles = "COORDONATOR")]
public class AnulariController(IPanouCoordonatorService panou) : ControllerBase
{
    [HttpPost]
    public async Task<IActionResult> Anuleaza(Guid id, AnulareRequest cerere, CancellationToken ct)
    {
        var r = await panou.AnuleazaAsync(id, User.UtilizatorId(), cerere.Motiv, ct);

        return r.Tip switch
        {
            TipRezultatAnulare.Ok => Ok(new { mesaj = r.Mesaj }),
            TipRezultatAnulare.DateInvalide => ValidationProblem(new ValidationProblemDetails(r.Erori) { Detail = r.Mesaj }),
            TipRezultatAnulare.Negasit => Problem(detail: r.Mesaj, statusCode: StatusCodes.Status404NotFound),
            TipRezultatAnulare.Interzis => Problem(detail: r.Mesaj, statusCode: StatusCodes.Status403Forbidden),
            _ => Problem(detail: r.Mesaj, statusCode: StatusCodes.Status409Conflict)
        };
    }
}
