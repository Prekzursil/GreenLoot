namespace GreenLoot.Application.Moderare;

public interface IModerareService
{
    Task<IReadOnlyList<CerereCoordonatorDto>> CereriCoordonatorAsync(CancellationToken ct = default);
    Task<RezultatModerare> AprobaCoordonatorAsync(Guid utilizatorId, Guid adminId, CancellationToken ct = default);
    Task<RezultatModerare> RespingeCoordonatorAsync(Guid utilizatorId, Guid adminId, string motiv, CancellationToken ct = default);

    Task<IReadOnlyList<ActiunePropusaDto>> ActiuniPropuseAsync(CancellationToken ct = default);
    Task<RezultatModerare> AprobaActiuneAsync(Guid actiuneId, Guid adminId, CancellationToken ct = default);
    Task<RezultatModerare> RespingeActiuneAsync(Guid actiuneId, Guid adminId, string motiv, CancellationToken ct = default);

    Task<IReadOnlyList<ActiuneNevalidataDto>> ActiuniNevalidateAsync(CancellationToken ct = default);
}
