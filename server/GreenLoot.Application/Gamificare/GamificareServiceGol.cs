namespace GreenLoot.Application.Gamificare;

// Implementare temporară: validarea merge fără puncte până e gata calculul de XP (Sprint 2, Alexia).
public sealed class GamificareServiceGol : IGamificareService
{
    public Task AplicaValidareAsync(Guid actiuneId, CancellationToken ct = default) => Task.CompletedTask;
}