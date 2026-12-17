using GreenLoot.Application.Auth;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace GreenLoot.Infrastructure.Identity;

public sealed class StareContActualaService(UserManager<ApplicationUser> useri, IMemoryCache cache) : IStareContActuala
{
    // cât timp o valoare rămâne în cache, fie citită din baza de date, fie scrisă după o schimbare: o suspendare
    // sau o schimbare de rol se aplică în cel mult 30 de secunde, fără o interogare la fiecare cerere
    public static readonly TimeSpan Valabilitate = TimeSpan.FromSeconds(30);

    // intrările din cache și hotărârea ce se poate pune în ele (StareContCache)
    private readonly StareContCache stari = new(cache, Valabilitate);

    public Task<StareCont?> ActualaAsync(Guid id, CancellationToken ct = default) =>
        stari.ActualaAsync(id, CitesteAsync, ct);

    // se șterge, nu se înlocuiește cu starea nouă, iar fiecare cerere de după ștergere citește starea din
    // baza de date
    public void Invalidateaza(Guid id) => stari.Sterge(id);

    // după ce contul și-a schimbat singur parola, în cache se pune deodată starea de după schimbare: o simplă
    // ștergere lăsa loc cazului din StareContCache (o citire pornită înainte de commit punea starea veche înapoi)
    public void Scrie(Guid id, StareCont stare) => stari.Scrie(id, stare);

    private async Task<StareCont?> CitesteAsync(Guid id, CancellationToken ct) =>
        await useri.Users
            .AsNoTracking()
            .Where(u => u.Id == id)
            .Select(u => new StareCont(u.Rol, u.Status, u.SecurityStamp))
            .FirstOrDefaultAsync(ct);
}
