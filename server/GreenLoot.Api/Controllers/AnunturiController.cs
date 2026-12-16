using GreenLoot.Api.Extensions;
using GreenLoot.Application.Anunturi;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLoot.Api.Controllers;

// Anunțul coordonatorului către voluntarii înscriși la acțiunea lui (CF-C08).
// Ruta e sub /api/actiuni/{id}, ca și înscrierea și anularea.
// Erorile de reguli de afaceri (404, 403, 409, 400 la mesaj) ajung la handlerul global de excepții.
[ApiController]
[Route("api/actiuni/{id:guid}/anunt")]
[Authorize(Roles = "COORDONATOR")]
public class AnunturiController(IAnunturiService anunturi) : ControllerBase
{
    [HttpPost]
    public async Task<IActionResult> Adauga(Guid id, AnuntRequest cerere, CancellationToken ct)
    {
        // id-ul coordonatorului vine din token, nu din cerere
        var notificari = await anunturi.AdaugaAsync(id, User.UtilizatorId(), cerere.Mesaj, ct);
        return Ok(new { notificari });
    }
}
