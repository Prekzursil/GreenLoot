namespace GreenLoot.Application.Progres;

public interface IProgresService
{
    Task<ProgresDto> ProgresAsync(Guid voluntarId, CancellationToken ct = default);

    // catalogul insignelor EPIC 1 ale voluntarului: obținute și neobținute (W04)
    Task<IReadOnlyList<InsignaDto>> InsigneAsync(Guid voluntarId, CancellationToken ct = default);
}
