using GreenLoot.Domain.Enums;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GreenLoot.Infrastructure.Identity;

// Contul tehnic SISTEM: autorul operațiilor automate din jurnalul de audit (jobul de statusuri,
// notificările). Nu are parolă, deci nu se poate autentifica.
// Îl creează aplicarea migrărilor, în orice instalare, cu sau fără date demo: înainte îl creau doar
// datele demo, deci o instalare pornită fără ele (Demo:Seed oprit) nu îl avea, iar jobul de statusuri
// eșua la fiecare rulare (R-52).
public static class ContTehnic
{
    public const string Email = "sistem@greenloot.test";

    // id-ul contului; îl creează dacă lipsește
    public static async Task<Guid> AsiguraAsync(IServiceProvider servicii, CancellationToken ct = default)
    {
        var useri = servicii.GetRequiredService<UserManager<ApplicationUser>>();

        var idExistent = await useri.Users
            .Where(u => u.Rol == RolUtilizator.SISTEM)
            .Select(u => (Guid?)u.Id)
            .FirstOrDefaultAsync(ct);

        if (idExistent is not null)
        {
            return idExistent.Value;
        }

        // orașul 1 (București) există în orice instalare: îl inserează migrarea inițială
        var cont = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            UserName = Email,
            Email = Email,
            EmailConfirmed = true,
            Prenume = "Sistem",
            Nume = "GreenLoot",
            Rol = RolUtilizator.SISTEM,
            OrasId = 1,
            ConsimtamantLa = DateTime.UtcNow
        };

        var rezultat = await useri.CreateAsync(cont);

        if (!rezultat.Succeeded)
        {
            var erori = string.Join("; ", rezultat.Errors.Select(e => e.Description));
            throw new InvalidOperationException($"Contul tehnic {Email} nu a putut fi creat: {erori}");
        }

        return cont.Id;
    }
}
