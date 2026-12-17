using GreenLoot.Application.Moderare;

namespace GreenLoot.Application.AdminConturi;

// Administrarea conturilor de către administrator (raport, W15 „Administrare”: căutare, suspendare, reactivare,
// deblocare, resetarea parolei, al doilea administrator). Fiecare decizie e o singură tranzacție: schimbarea
// contului, intrarea din jurnalul de audit și notificarea se salvează împreună sau deloc.
public interface IAdminConturiService
{
    Task<PaginaUtilizatoriDto> ListaAsync(ListaUtilizatoriRequest cerere, CancellationToken ct = default);

    // datele invalide se aruncă ca EroareRegulaAfaceri (400, cu erorile pe câmpurile lor); un cont negăsit sau
    // într-o stare din care decizia nu se mai poate lua se întoarce ca la moderare (Negasit, Conflict)
    Task<RezultatModerare> SuspendaAsync(Guid id, Guid adminId, string? motiv, CancellationToken ct = default);
    Task<RezultatModerare> ReactivazaAsync(Guid id, Guid adminId, CancellationToken ct = default);
    Task<RezultatModerare> DeblocheazaAsync(Guid id, Guid adminId, CancellationToken ct = default);

    // parola temporară există doar în valoarea rezultatului, pentru răspuns: nu se scrie nicăieri
    Task<RezultatCuValoare<string>> ResetareParolaAsync(Guid id, Guid adminId, CancellationToken ct = default);
    Task<RezultatCuValoare<AdministratorCreat>> CreazaAdministratorAsync(
        CreareAdministratorRequest cerere, Guid adminId, CancellationToken ct = default);
}
