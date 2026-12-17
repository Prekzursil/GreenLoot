using GreenLoot.Application.Common;
using GreenLoot.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GreenLoot.Infrastructure.Identity;

// Numărătoarea încercărilor de autentificare ale unui cont, pe care o ține Identity pentru
// blocare (vezi BlocareCont). Se scrie într-un context separat de cel al cererii, ca să fie
// păstrată și atunci când cererea nu se termină cu commit (de exemplu retrimiterea unei cereri
// de coordonator cu parola greșită) și ca blocarea să conteze la fel pe toate căile.
//
// Încercarea se rezervă ÎNAINTE de verificarea parolei, cu rândul contului blocat pe durata
// tranzacției: cererile paralele pentru același cont trec rând pe rând, fiecare primește al ei
// număr, iar cele de după limită sunt refuzate fără să mai verifice vreo parolă. Dacă
// numărătoarea s-ar scrie după verificare (citire, incrementare, scriere prin UserManager),
// cererile trimise odată ar trece toate peste citire înainte de prima incrementare, iar cea
// mai mare parte a lor ar pierde la concurrency stamp: limita ar conta doar rând pe rând.
public sealed class IncercariAutentificare(IServiceScopeFactory scopuri)
{
    public async Task<RezervareIncercare> RezervaAsync(Guid id, CancellationToken ct = default)
    {
        using var scope = scopuri.CreateScope();
        var useri = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var db = scope.ServiceProvider.GetRequiredService<GreenLootDbContext>();
        var limita = Math.Max(1, useri.Options.Lockout.MaxFailedAccessAttempts);
        var durata = useri.Options.Lockout.DefaultLockoutTimeSpan;

        return await Tranzactii.CuReincercareAsync(db, async token =>
        {
            var cont = (await db.Users
                    .FromSql($"SELECT * FROM utilizator WHERE id = {id} FOR UPDATE")
                    .ToListAsync(token))
                .SingleOrDefault();

            if (cont is null)
            {
                return RezervareIncercare.Verifica;
            }

            // blocat de o altă cerere, între citirea din contextul cererii și acest moment
            if (BlocareCont.EsteBlocat(cont))
            {
                return new RezervareIncercare(false, cont.LockoutEnd, cont.AccessFailedCount, false);
            }

            // o blocare veche, sub care a trecut termenul, încheie seria: numărătoarea pornește din nou
            if (cont.LockoutEnd is not null)
            {
                cont.LockoutEnd = null;
                cont.AccessFailedCount = 0;
            }

            cont.AccessFailedCount += 1;
            var aBlocat = cont.AccessFailedCount >= limita;
            if (aBlocat)
            {
                cont.LockoutEnd = DateTimeOffset.UtcNow + durata;
            }

            // ca la UserManager.UpdateAsync: o scriere pornită înainte de aceasta, cu valoarea veche
            // a numărătorii, e refuzată la concurrency stamp în loc să o scrie peste
            cont.ConcurrencyStamp = Guid.NewGuid().ToString();
            await db.SaveChangesAsync(token);

            // și încercarea care atinge limita mai verifică parola: o parolă corectă pe al N-lea loc
            // reușește și șterge numărătoarea, ca la orice autentificare reușită
            return new RezervareIncercare(true, null, cont.AccessFailedCount, aBlocat);
        }, ct);
    }

    // o autentificare reușită: numărătoarea și termenul de blocare se șterg, tot sub rândul blocat
    public async Task ReusitAsync(Guid id)
    {
        using var scope = scopuri.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<GreenLootDbContext>();

        await Tranzactii.CuReincercareAsync(db, async token =>
        {
            var cont = (await db.Users
                    .FromSql($"SELECT * FROM utilizator WHERE id = {id} FOR UPDATE")
                    .ToListAsync(token))
                .SingleOrDefault();

            if (cont is null)
            {
                return 0;
            }

            cont.AccessFailedCount = 0;
            cont.LockoutEnd = null;
            cont.ConcurrencyStamp = Guid.NewGuid().ToString();
            await db.SaveChangesAsync(token);
            return 0;
        });
    }
}

// rezultatul rezervării unei încercări, înainte de verificarea parolei: parola mai poate fi
// verificată (Acceptata), sau contul e blocat până la BlocataPanaLa. Numar e al câtelea eșec la
// rând ar fi verificarea, iar ABlocat spune dacă această rezervare a atins limita și a blocat contul.
public readonly record struct RezervareIncercare(
    bool Acceptata,
    DateTimeOffset? BlocataPanaLa,
    int Numar,
    bool ABlocat)
{
    public static readonly RezervareIncercare Verifica = new(true, null, 0, false);
}
