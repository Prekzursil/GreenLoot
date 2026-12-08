using GreenLoot.Application.CereriCoordonator;
using Microsoft.AspNetCore.Mvc;

namespace GreenLoot.Api.Controllers;

[ApiController]
[Route("api/cereri-coordonator")]
public class CereriCoordonatorController(ICereriCoordonatorService cereri) : ControllerBase
{
    [HttpPost]
    public async Task<IActionResult> Trimite(CerereCoordonatorRequest cerere, CancellationToken ct)
    {
        var r = await cereri.TrimiteAsync(cerere, ct);

        return r.Tip switch
        {
            TipRezultatCerere.Trimisa or TipRezultatCerere.Retrimisa =>
                StatusCode(StatusCodes.Status201Created, new { mesaj = r.Mesaj }),

            TipRezultatCerere.DateInvalide => ValidationProblem(
                new ValidationProblemDetails(r.Erori) { Detail = r.Mesaj }),

            TipRezultatCerere.EmailFolosit => Conflict(
                new ValidationProblemDetails(r.Erori)
                {
                    Status = StatusCodes.Status409Conflict,
                    Detail = r.Mesaj
                }),

            _ => Problem(detail: r.Mesaj, statusCode: StatusCodes.Status409Conflict)
        };
    }
}
