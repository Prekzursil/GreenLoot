using GreenLoot.Api.Extensions;
using GreenLoot.Application.Inscrieri;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GreenLoot.Api.Controllers;

[ApiController]
[Route("api/actiuni/{id:guid}/inscrieri")]
[Authorize(Roles = "VOLUNTAR")]
public class InscrieriController(IInscrieriService inscrieri) : ControllerBase
{
    [HttpPost]
    public async Task<IActionResult> Inscrie(Guid id, CancellationToken ct)
    {
        // id-ul voluntarului vine din token, nu din cerere
        var voluntarId = User.UtilizatorId();

        try
        {
            return Raspuns(await inscrieri.InscrieAsync(id, voluntarId, ct));
        }
        catch (DbUpdateException)
        {
            return Problem(detail: "Ești deja înscris la această acțiune.", statusCode: StatusCodes.Status409Conflict);
        }
    }

    [HttpDelete]
    public async Task<IActionResult> Retrage(Guid id, CancellationToken ct)
    {
        var voluntarId = User.UtilizatorId();
        return Raspuns(await inscrieri.RetrageAsync(id, voluntarId, ct));
    }

    private IActionResult Raspuns(RezultatInscriere r) => r.Tip switch
    {
        TipRezultat.Ok => Ok(new { statusInscriere = r.StatusInscriere, locuriLibere = r.LocuriLibere }),
        TipRezultat.Negasit => Problem(detail: r.Mesaj, statusCode: StatusCodes.Status404NotFound),
        _ => Problem(detail: r.Mesaj, statusCode: StatusCodes.Status409Conflict)
    };
}