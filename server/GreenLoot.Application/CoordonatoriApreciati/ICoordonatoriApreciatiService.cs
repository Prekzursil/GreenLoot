namespace GreenLoot.Application.CoordonatoriApreciati;

public interface ICoordonatoriApreciatiService
{
    // „Coordonatori apreciați în regiunea ta” (W02): cel mult trei coordonatori, după scor; goală când
    // voluntarul nu are oraș în cont sau când în regiunea lui nu e niciunul apreciat
    Task<IReadOnlyList<CoordonatorApreciatDto>> ApreciatiAsync(Guid voluntarId, CancellationToken ct = default);
}
