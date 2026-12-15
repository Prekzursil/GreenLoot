namespace GreenLoot.Application.ContulMeu;

public interface IContulMeuService
{
    Task<ContulMeuDto?> DateleAsync(Guid utilizatorId, CancellationToken ct = default);

    Task<RezultatContulMeu> ModificaAsync(Guid utilizatorId, ModificareContRequest cerere, CancellationToken ct = default);

    Task<RezultatContulMeu> SchimbaParolaAsync(Guid utilizatorId, SchimbareParolaRequest cerere, CancellationToken ct = default);
}
