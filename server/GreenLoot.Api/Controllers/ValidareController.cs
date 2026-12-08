using GreenLoot.Api.Extensions;
using GreenLoot.Application.Actiuni;
using GreenLoot.Application.Validare;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLoot.Api.Controllers;

// W09: validarea participării, doar pentru coordonatorul acțiunii
[ApiController]
[Route("api/actiuni/{id:guid}")]
[Authorize(Roles = "COORDONATOR")]
public class ValidareController(IValidareService validare) : ControllerBase
{
    [HttpGet("inscrieri")]
    public async Task<IActionResult> Lista(Guid id, CancellationToken ct) =>
        Raspuns(await validare.ListaAsync(User.UtilizatorId(), id, ct));

    [HttpPost("validare")]
    public async Task<IActionResult> Valideaza(Guid id, [FromBody] ValidareRequest cerere, CancellationToken ct) =>
        Raspuns(await validare.ValideazaAsync(User.UtilizatorId(), id, cerere, ct));

    private IActionResult Raspuns<T>(RezultatActiune<T> r) => r.Tip switch
    {
        TipRezultatActiune.Ok => Ok(r.Valoare),
        TipRezultatActiune.Negasit => Problem(detail: r.Mesaj, statusCode: StatusCodes.Status404NotFound),
        TipRezultatActiune.Interzis => Problem(detail: r.Mesaj, statusCode: StatusCodes.Status403Forbidden),
        TipRezultatActiune.Conflict => Problem(detail: r.Mesaj, statusCode: StatusCodes.Status409Conflict),
        _ => ValidationProblem(new ValidationProblemDetails(r.Erori!)
        {
            Detail = "Verifică datele trimise."
        })
    };
}