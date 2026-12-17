using GreenLoot.Infrastructure.Identity;
using GreenLoot.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using MySqlConnector;

namespace GreenLoot.Api.Extensions;

// Aplicarea migrărilor la pornire, cu reîncercare: în Docker containerele pot porni în orice
// ordine, iar baza de date are nevoie de câteva secunde (de minute la prima inițializare) ca
// să accepte conexiuni și să aibă creat utilizatorul aplicației.
public static class MigrariBaza
{
    // cât timp se reîncearcă, în total, înainte ca pornirea să eșueze
    private static readonly TimeSpan LimitaTotala = TimeSpan.FromSeconds(90);

    private static readonly TimeSpan PauzaIntreIncercari = TimeSpan.FromSeconds(5);

    public static async Task AplicaCuReincercareAsync(IServiceProvider servicii, ILogger log, CancellationToken ct)
    {
        var limita = DateTime.UtcNow.Add(LimitaTotala);

        for (var incercare = 1; ; incercare++)
        {
            try
            {
                // un scope nou la fiecare încercare, deci un DbContext curat
                using var scope = servicii.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<GreenLootDbContext>();
                await db.Database.MigrateAsync(ct);

                // contul tehnic al operațiilor automate, în orice instalare, cu sau fără date demo
                await ContTehnic.AsiguraAsync(scope.ServiceProvider, ct);
                return;
            }
            catch (Exception ex) when (EsteEroareTrecatoare(ex))
            {
                // timpul a expirat: eroarea se propagă și pornirea eșuează (containerul va reporni)
                if (DateTime.UtcNow >= limita || ct.IsCancellationRequested)
                {
                    throw;
                }

                log.LogWarning(ex,
                    "Baza de date nu este disponibilă pentru migrări (încercarea {Incercare}); se reîncearcă peste {Secunde} s",
                    incercare, PauzaIntreIncercari.TotalSeconds);
                await Task.Delay(PauzaIntreIncercari, ct);
            }
        }
    }

    // erori trecătoare: baza nu răspunde încă, conexiune refuzată, utilizatorul încă negăsit,
    // timp depășit; se caută în tot lanțul excepțiilor
    private static bool EsteEroareTrecatoare(Exception ex)
    {
        for (var curent = ex; curent is not null; curent = curent.InnerException)
        {
            if (curent is MySqlException or TimeoutException)
            {
                return true;
            }
        }

        return false;
    }
}
