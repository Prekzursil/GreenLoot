using GreenLoot.Domain.Enums;

namespace GreenLoot.Application.Auth;

// Rolul, starea și ștampa curentă ale unui cont.
// Token-ul JWT reține rolul și ștampa de la emitere, deci după suspendarea unui cont, după
// schimbarea rolului lui sau după o schimbare de parolă token-ul vechi nu mai trebuie
// acceptat (vezi StareContMiddleware).
// Stampa e opțională (null) la construcții, ca să rămână valabile cele cu două argumente.
public record StareCont(RolUtilizator Rol, StatusUtilizator Status, string? Stampa = null);

public interface IStareContActuala
{
    // null când contul nu mai există; valoarea se ține în cache 30 de secunde pe utilizator
    Task<StareCont?> ActualaAsync(Guid id, CancellationToken ct = default);

    // șterge starea contului din cache, după o schimbare făcută de administrator (suspendare, reactivare,
    // resetarea parolei) sau după ce contul și-a schimbat singur parola: următoarea cerere a contului o
    // citește din baza de date, fără să mai aștepte
    void Invalidateaza(Guid id);
}
