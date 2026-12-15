namespace GreenLoot.Application.Istoric;

public interface IIstoricService
{
    Task<IstoricDto> IstoricAsync(Guid voluntarId, CancellationToken ct = default);

    // ordonate ca în GamificareService: primul e cel care se folosește la următoarea participare validată
    Task<IReadOnlyList<BoostDto>> BoosturiAsync(Guid voluntarId, CancellationToken ct = default);
}
