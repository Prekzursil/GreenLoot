using GreenLoot.Domain.Enums;

namespace GreenLoot.Application.Auth;

// Rolul și starea curentă ale unui cont.
// Token-ul JWT reține rolul de la autentificare, deci după suspendarea unui cont sau după
// schimbarea rolului lui token-ul vechi nu mai trebuie acceptat (vezi StareContMiddleware).
public record StareCont(RolUtilizator Rol, StatusUtilizator Status);

public interface IStareContActuala
{
    // null când contul nu mai există; valoarea se ține în cache 30 de secunde pe utilizator
    Task<StareCont?> ActualaAsync(Guid id, CancellationToken ct = default);

    // șterge starea contului din cache, după o schimbare făcută de administrator (suspendare, reactivare,
    // resetarea parolei): următoarea cerere a contului o citește din baza de date, fără să mai aștepte
    void Invalidateaza(Guid id);
}
