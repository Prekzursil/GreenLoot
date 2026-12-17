namespace GreenLoot.Application.Istoric;

public interface IIstoricService
{
    Task<IstoricDto> IstoricAsync(Guid voluntarId, CancellationToken ct = default);

    // CSV-ul acelorași participări (GET /api/eu/istoric/export), cu numele fișierului
    Task<CsvIstoric.Rezultat> ExportCsvAsync(Guid voluntarId, CancellationToken ct = default);

    // ordonate ca în GamificareService: primul e cel care se folosește la următoarea participare validată
    Task<IReadOnlyList<BoostDto>> BoosturiAsync(Guid voluntarId, CancellationToken ct = default);
}
