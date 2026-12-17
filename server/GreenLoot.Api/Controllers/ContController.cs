using GreenLoot.Api.Extensions;
using GreenLoot.Application.ContulMeu;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLoot.Api.Controllers;

// pagina Contul meu, pentru orice rol
[ApiController]
[Route("api/cont")]
[Authorize]
public class ContController(IContulMeuService contulMeu) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Datele(CancellationToken ct) =>
        await contulMeu.DateleAsync(User.UtilizatorId(), ct) is { } date
            ? Ok(date)
            : Problem(detail: "Contul nu mai este activ.", statusCode: StatusCodes.Status403Forbidden);

    [HttpPut]
    public async Task<IActionResult> Modifica(ModificareContRequest cerere, CancellationToken ct) =>
        Raspuns(await contulMeu.ModificaAsync(User.UtilizatorId(), cerere, ct), r => Ok(r.Cont));

    // o parolă curentă greșită dă 400, nu 401: clientul deconectează utilizatorul la orice 401. Schimbarea
    // reușită răspunde 200 cu { token, expiraLa }, nu 204: parola nouă a schimbat și ștampa contului, deci
    // tokenul de dinainte nu mai e primit, iar clientul îl ține pe cel din răspuns (R-67)
    [HttpPut("parola")]
    public async Task<IActionResult> SchimbaParola(SchimbareParolaRequest cerere, CancellationToken ct) =>
        Raspuns(await contulMeu.SchimbaParolaAsync(User.UtilizatorId(), cerere, ct),
            r => Ok(new { token = r.TokenNou!.Token, expiraLa = r.TokenNou.ExpiraLa }));

    private IActionResult Raspuns(RezultatContulMeu rezultat, Func<RezultatContulMeu, IActionResult> succes) =>
        rezultat.Eroare switch
        {
            null => succes(rezultat),
            EroareContulMeu.DateInvalide => ValidationProblem(
                new ValidationProblemDetails(rezultat.Erori) { Detail = rezultat.Mesaj }),
            EroareContulMeu.Conflict => Problem(detail: rezultat.Mesaj, statusCode: StatusCodes.Status409Conflict),
            _ => Problem(detail: rezultat.Mesaj, statusCode: StatusCodes.Status403Forbidden)
        };
}
