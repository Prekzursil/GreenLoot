using GreenLoot.Api.Extensions;
using GreenLoot.Application.Actiuni;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLoot.Api.Controllers;

// W08: propunerea și modificarea acțiunilor, doar pentru coordonatori
[ApiController]
[Route("api/actiuni")]
[Authorize(Roles = "COORDONATOR")]
public class ActiuniCoordonatorController(IActiuniCoordonatorService actiuni) : ControllerBase
{
    [HttpPost]
    public async Task<IActionResult> Propune([FromBody] ActiuneRequest cerere, CancellationToken ct)
    {
        // id-ul coordonatorului vine din token, nu din cerere
        var rezultat = await actiuni.CreeazaAsync(User.UtilizatorId(), cerere, ct);
        return Raspuns(rezultat, StatusCodes.Status201Created);
    }

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Modifica(Guid id, [FromBody] ActiuneRequest cerere, CancellationToken ct)
    {
        var rezultat = await actiuni.ModificaAsync(User.UtilizatorId(), id, cerere, ct);
        return Raspuns(rezultat);
    }

    // datele curente ale acțiunii, ca să se completeze formularul de modificare
    [HttpGet("{id:guid}/formular")]
    public async Task<IActionResult> PentruFormular(Guid id, CancellationToken ct)
    {
        var rezultat = await actiuni.PentruFormularAsync(User.UtilizatorId(), id, ct);
        return Raspuns(rezultat);
    }

    private IActionResult Raspuns<T>(RezultatActiune<T> r, int codOk = StatusCodes.Status200OK) => r.Tip switch
    {
        TipRezultatActiune.Ok => StatusCode(codOk, r.Valoare),
        TipRezultatActiune.Negasit => Problem(detail: r.Mesaj, statusCode: StatusCodes.Status404NotFound),
        TipRezultatActiune.Interzis => Problem(detail: r.Mesaj, statusCode: StatusCodes.Status403Forbidden),
        TipRezultatActiune.Conflict => Problem(detail: r.Mesaj, statusCode: StatusCodes.Status409Conflict),
        _ => ValidationProblem(new ValidationProblemDetails(r.Erori!)
        {
            Detail = "Verifică câmpurile marcate."
        })
    };
}