namespace GreenLoot.Application.Clasamente;

public interface IClasamenteService
{
    Task<IReadOnlyList<RegiuneClasamentDto>> RegiuniAsync(Guid voluntarId, CancellationToken ct = default);

    Task<LigaDto> LigaAsync(Guid voluntarId, CancellationToken ct = default);
}
