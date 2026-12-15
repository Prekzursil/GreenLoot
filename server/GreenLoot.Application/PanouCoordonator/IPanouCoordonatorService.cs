namespace GreenLoot.Application.PanouCoordonator;

public interface IPanouCoordonatorService
{
    Task<IReadOnlyList<ActiuneCoordonatorDto>> ActiunileAsync(Guid coordonatorId, CancellationToken ct = default);

    Task<RezultatAnulare> AnuleazaAsync(Guid actiuneId, Guid coordonatorId, string motiv, CancellationToken ct = default);

    Task<ScorCoordonatorDto> ScorAsync(Guid coordonatorId, CancellationToken ct = default);
}
