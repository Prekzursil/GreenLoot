namespace GreenLoot.Application.Auth;

public interface IAuthService
{
    // cont nou cu rolul VOLUNTAR + profilul de voluntar, în aceeași tranzacție
    Task<RezultatAuth> InregistreazaAsync(InregistrareRequest cerere, CancellationToken ct = default);

    // login: întoarce token-ul JWT (id, email, rol)
    Task<RezultatAuth> AutentificaAsync(AutentificareRequest cerere);
}
