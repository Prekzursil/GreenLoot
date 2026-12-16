using GreenLoot.Api.Extensions;
using GreenLoot.Application.Istoric;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLoot.Api.Controllers;

// istoricul participărilor (CF-V17) și boost-urile disponibile (CF-C12) ale voluntarului logat
[ApiController]
[Route("api/eu")]
[Authorize(Roles = "VOLUNTAR")]
public class IstoricController(IIstoricService istoric) : ControllerBase
{
    [HttpGet("istoric")]
    public async Task<IActionResult> Istoric(CancellationToken ct) =>
        Ok(await istoric.IstoricAsync(User.UtilizatorId(), ct));

    // exportul CSV al istoricului (CF-V17), generat la cerere, din aceleași participări; id-ul vine din token
    [HttpGet("istoric/export")]
    public async Task<IActionResult> ExportIstoric(CancellationToken ct)
    {
        var csv = await istoric.ExportCsvAsync(User.UtilizatorId(), ct);
        // antetul din specificație (CF-V17): îl scriem noi, iar File(...) fără nume de descărcare nu-l mai atinge
        Response.Headers.ContentDisposition = CsvIstoric.AntetAtasament(csv.NumeFisier);
        return File(csv.Octeti, CsvIstoric.TipContinut);
    }

    [HttpGet("boost")]
    public async Task<IActionResult> Boost(CancellationToken ct) =>
        Ok(await istoric.BoosturiAsync(User.UtilizatorId(), ct));
}
