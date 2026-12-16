using GreenLoot.Api.Extensions;
using GreenLoot.Application.Inscrieri;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MySqlConnector;

namespace GreenLoot.Api.Controllers;

[ApiController]
[Route("api/actiuni/{id:guid}/inscrieri")]
[Authorize(Roles = "VOLUNTAR")]
public class InscrieriController(IInscrieriService inscrieri) : ControllerBase
{
    [HttpPost]
    public async Task<IActionResult> Inscrie(Guid id, CancellationToken ct)
    {
        var voluntarId = User.UtilizatorId();

        try
        {
            return Raspuns(await inscrieri.InscrieAsync(id, voluntarId, ct));
        }
        catch (DbUpdateException ex) when (ex.InnerException is MySqlException { Number: 1062 })
        {
            // doar încălcarea indexului unic (acțiune, voluntar) înseamnă „deja înscris” (MySQL 1062, ER_DUP_ENTRY);
            // orice altă eroare de salvare ajunge la handlerul global, care nu mai răspunde cu acest mesaj (CR-1.8)
            return Problem(detail: "Ești deja înscris la această acțiune.", statusCode: StatusCodes.Status409Conflict);
        }
    }

    [HttpDelete]
    public async Task<IActionResult> Retrage(Guid id, CancellationToken ct)
    {
        var voluntarId = User.UtilizatorId();
        return Raspuns(await inscrieri.RetrageAsync(id, voluntarId, ct));
    }

    // acțiunea plină și intervalul suprapus sunt refuzate de serviciu cu 400 (EroareRegulaAfaceri,
    // preluată de handlerul global); aici mai rămân 200, 404 și conflictul 409
    private IActionResult Raspuns(RezultatInscriere r) => r.Tip switch
    {
        TipRezultat.Ok => Ok(new
        {
            statusInscriere = r.StatusInscriere,
            locuriLibere = r.LocuriLibere,
            retragereTarzie = r.RetragereTarzie
        }),
        TipRezultat.Negasit => Problem(detail: r.Mesaj, statusCode: StatusCodes.Status404NotFound),
        _ => Problem(detail: r.Mesaj, statusCode: StatusCodes.Status409Conflict)
    };
}