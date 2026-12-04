namespace GreenLoot.Application.Progres;

public interface IProgresService
{
    Task<ProgresDto> ProgresAsync(Guid voluntarId, CancellationToken ct = default);
}
