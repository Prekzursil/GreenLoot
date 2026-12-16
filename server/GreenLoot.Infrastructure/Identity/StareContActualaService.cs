using GreenLoot.Domain.Enums;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace GreenLoot.Infrastructure.Identity;

// Rolul și starea curentă ale unui cont.
// Token-ul JWT reține rolul de la autentificare, deci după suspendarea unui cont sau după
// schimbarea rolului lui token-ul vechi nu mai trebuie acceptat (vezi StareContMiddleware).
public record StareCont(RolUtilizator Rol, StatusUtilizator Status);

public interface IStareContActuala
{
    // null când contul nu mai există; valoarea se ține în cache 30 de secunde pe utilizator
    Task<StareCont?> ActualaAsync(Guid id, CancellationToken ct = default);
}

public sealed class StareContActualaService(UserManager<ApplicationUser> useri, IMemoryCache cache) : IStareContActuala
{
    // cât timp o valoare citită din baza de date rămâne bună: o suspendare sau o schimbare de rol
    // se aplică în cel mult 30 de secunde, fără o interogare la fiecare cerere
    public static readonly TimeSpan Valabilitate = TimeSpan.FromSeconds(30);

    // prin înveliș se poate memora în cache și „contul nu mai există"
    private sealed record Valoare(StareCont? Stare);

    public async Task<StareCont?> ActualaAsync(Guid id, CancellationToken ct = default)
    {
        var valoare = await cache.GetOrCreateAsync($"stare-cont:{id}", async entry =>
        {
            entry.SetAbsoluteExpiration(Valabilitate);

            var stare = await useri.Users
                .AsNoTracking()
                .Where(u => u.Id == id)
                .Select(u => new StareCont(u.Rol, u.Status))
                .FirstOrDefaultAsync(ct);

            return new Valoare(stare);
        });

        return valoare?.Stare;
    }
}
