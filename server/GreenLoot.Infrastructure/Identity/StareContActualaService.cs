using GreenLoot.Application.Auth;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace GreenLoot.Infrastructure.Identity;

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
                .Select(u => new StareCont(u.Rol, u.Status, u.SecurityStamp))
                .FirstOrDefaultAsync(ct);

            return new Valoare(stare);
        });

        return valoare?.Stare;
    }

    // se șterge, nu se înlocuiește cu starea nouă, iar fiecare cerere de după ștergere citește starea din
    // baza de date. Un singur caz scapă: o citire pornită înainte de commit și terminată după ștergere
    // poate pune înapoi starea veche, pentru cel mult încă valabilitatea unei intrări (30 de secunde)
    public void Invalidateaza(Guid id) => cache.Remove($"stare-cont:{id}");
}
