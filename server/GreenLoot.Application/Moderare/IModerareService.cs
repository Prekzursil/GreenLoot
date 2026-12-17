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

    // acțiunile publicate direct de coordonatori, retragerea uneia dintre ele și permisiunea de a publica direct (CF-A02)
    Task<IReadOnlyList<ActiunePublicataDirectDto>> ActiuniPublicateDirectAsync(CancellationToken ct = default);
    Task<IReadOnlyList<CoordonatorAdminDto>> CoordonatoriAsync(CancellationToken ct = default);
    // permite: null când cererea nu spune dacă permisiunea se dă sau se ia (400)
    Task<RezultatModerare> SeteazaPublicareDirectaAsync(
        Guid utilizatorId, Guid adminId, bool? permite, CancellationToken ct = default);
    Task<RezultatModerare> RetrageActiuneAsync(Guid actiuneId, Guid adminId, string? motiv, CancellationToken ct = default);
}
