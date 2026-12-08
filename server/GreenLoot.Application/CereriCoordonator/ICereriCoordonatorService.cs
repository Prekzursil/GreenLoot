namespace GreenLoot.Application.CereriCoordonator;

public interface ICereriCoordonatorService
{
    Task<RezultatCerereCoordonator> TrimiteAsync(CerereCoordonatorRequest cerere, CancellationToken ct = default);
}
