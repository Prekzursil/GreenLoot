namespace GreenLoot.Application.Auth;

public interface IAuthService
{
   
    Task<RezultatAuth> InregistreazaAsync(InregistrareRequest cerere, CancellationToken ct = default);

   
    Task<RezultatAuth> AutentificaAsync(AutentificareRequest cerere);
}
