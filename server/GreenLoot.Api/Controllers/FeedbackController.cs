using GreenLoot.Api.Extensions;
using GreenLoot.Application.Actiuni;
using GreenLoot.Application.Evaluari;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLoot.Api.Controllers;

// CF-V21: evaluarea acțiunii de către voluntar, cu +5 XP
[ApiController]
[Route("api/actiuni/{id:guid}/feedback")]
[Authorize(Roles = "VOLUNTAR")]
public class FeedbackController(IEvaluariService evaluari) : ControllerBase
{
    [HttpPost]
    public async Task<IActionResult> Evalueaza(Guid id, [FromBody] EvaluareRequest cerere, CancellationToken ct)
    {
        var r = await evaluari.EvalueazaAsync(User.UtilizatorId(), id, cerere, ct);
        return r.Tip switch
        {
            TipRezultatActiune.Ok => StatusCode(StatusCodes.Status201Created, r.Valoare),
            TipRezultatActiune.Negasit => Problem(detail: r.Mesaj, statusCode: StatusCodes.Status404NotFound),
            _ => Problem(detail: r.Mesaj, statusCode: StatusCodes.Status409Conflict)
        };
    }
}
