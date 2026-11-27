using GreenLoot.Application.Auth;
using Microsoft.AspNetCore.Mvc;

namespace GreenLoot.Api.Controllers;

// Înregistrare și autentificare (A1, W01)
[ApiController]
[Route("api/auth")]
public class AuthController : ControllerBase
{
    private readonly IAuthService _auth;

    public AuthController(IAuthService auth)
    {
        _auth = auth;
    }

    // cont nou cu rolul VOLUNTAR (+ profilul de voluntar); utilizatorul primește direct tokenul
    [HttpPost("inregistrare")]
    public async Task<IActionResult> Inregistrare(InregistrareRequest cerere, CancellationToken ct)
    {
        var rezultat = await _auth.InregistreazaAsync(cerere, ct);

        return rezultat.Succes
            ? StatusCode(StatusCodes.Status201Created, rezultat.Raspuns)
            : Eroare(rezultat);
    }

    // login: token JWT cu id, email și rol
    [HttpPost("autentificare")]
    public async Task<IActionResult> Autentificare(AutentificareRequest cerere)
    {
        var rezultat = await _auth.AutentificaAsync(cerere);

        return rezultat.Succes
            ? Ok(rezultat.Raspuns)
            : Eroare(rezultat);
    }

    // erorile au formatul ProblemDetails
    private IActionResult Eroare(RezultatAuth rezultat) => rezultat.Eroare switch
    {
        EroareAuth.DateInvalide => ValidationProblem(
            new ValidationProblemDetails(rezultat.Erori) { Detail = rezultat.Mesaj }),

        EroareAuth.EmailFolosit => Conflict(
            new ValidationProblemDetails(rezultat.Erori)
            {
                Status = StatusCodes.Status409Conflict,
                Detail = rezultat.Mesaj
            }),

        EroareAuth.ContSuspendat => Problem(detail: rezultat.Mesaj, statusCode: StatusCodes.Status403Forbidden),

        _ => Problem(detail: rezultat.Mesaj, statusCode: StatusCodes.Status401Unauthorized)
    };
}
