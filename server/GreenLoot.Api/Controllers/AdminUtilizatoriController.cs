using GreenLoot.Api.Extensions;
using GreenLoot.Application.AdminConturi;
using GreenLoot.Application.Moderare;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLoot.Api.Controllers;

// administrarea conturilor (raport, W15), numai de administrator: listarea cu căutare, suspendarea, reactivarea,
// deblocarea, resetarea parolei și crearea altui administrator. Datele invalide aruncate de serviciu
// (EroareRegulaAfaceri) ajung la handlerul global de excepții, cu 400 și erorile pe câmpuri; refuzurile se
// răspund ca la moderare
[ApiController]
[Route("api/admin/utilizatori")]
[Authorize(Roles = "ADMIN")]
public class AdminUtilizatoriController(IAdminConturiService conturi) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Lista([FromQuery] ListaUtilizatoriRequest cerere, CancellationToken ct) =>
        Ok(await conturi.ListaAsync(cerere, ct));

    [HttpPost("{id:guid}/suspendare")]
    public async Task<IActionResult> Suspendare(Guid id, SuspendareRequest cerere, CancellationToken ct) =>
        Raspuns(await conturi.SuspendaAsync(id, User.UtilizatorId(), cerere.Motiv, ct));

    [HttpPost("{id:guid}/reactivare")]
    public async Task<IActionResult> Reactivare(Guid id, CancellationToken ct) =>
        Raspuns(await conturi.ReactivazaAsync(id, User.UtilizatorId(), ct));

    [HttpPost("{id:guid}/deblocare")]
    public async Task<IActionResult> Deblocare(Guid id, CancellationToken ct) =>
        Raspuns(await conturi.DeblocheazaAsync(id, User.UtilizatorId(), ct));

    // singura dată când parola temporară apare în afară: în răspunsul către administrator
    [HttpPost("{id:guid}/resetare-parola")]
    public async Task<IActionResult> ResetareParola(Guid id, CancellationToken ct) =>
        CuValoare(await conturi.ResetareParolaAsync(id, User.UtilizatorId(), ct),
            parolaTemporara => Ok(new { parolaTemporara }));

    [HttpPost]
    public async Task<IActionResult> CreeazaAdministrator(CreareAdministratorRequest cerere, CancellationToken ct) =>
        CuValoare(await conturi.CreazaAdministratorAsync(cerere, User.UtilizatorId(), ct), cont =>
            StatusCode(StatusCodes.Status201Created,
                new { id = cont.Id, email = cont.Email, parolaTemporara = cont.ParolaTemporara }));

    // rezultatul unei decizii cu valoare: refuzul se răspunde ca la moderare, altfel se răspunde valoarea
    // (parola temporară, contul administratorului creat)
    private IActionResult CuValoare<T>(RezultatCuValoare<T> rezultat, Func<T, IActionResult> raspuns) =>
        rezultat.Refuz is { } refuz ? Raspuns(refuz) : raspuns(rezultat.Valoare!);

    // regulile de afaceri aruncate de serviciu (EroareRegulaAfaceri) ajung la handlerul global de excepții
    private IActionResult Raspuns(RezultatModerare r) => r.Tip switch
    {
        TipRezultatModerare.Ok => Ok(new { mesaj = r.Mesaj }),
        TipRezultatModerare.Negasit => Problem(detail: r.Mesaj, statusCode: StatusCodes.Status404NotFound),
        _ => Problem(detail: r.Mesaj, statusCode: StatusCodes.Status409Conflict)
    };
}
