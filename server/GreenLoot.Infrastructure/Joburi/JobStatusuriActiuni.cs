using GreenLoot.Application.Joburi;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace GreenLoot.Infrastructure.Joburi;

// Rulează actualizarea statusurilor la pornirea API-ului și apoi periodic
// Regulile sunt în Application (ActualizareStatusuri); aici e doar programarea în timp
public sealed class JobStatusuriActiuni(
    IServiceScopeFactory scopuri,
    IOptions<JoburiOptions> optiuni,
    ILogger<JobStatusuriActiuni> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var interval = TimeSpan.FromMinutes(Math.Max(1, optiuni.Value.IntervalMinute));
        log.LogInformation("Jobul de statusuri pornește, cu rulare la fiecare {Minute} minute", interval.TotalMinutes);

        using var timer = new PeriodicTimer(interval);
        try
        {
            do
            {
                await RuleazaOdataAsync(stoppingToken);
            }
            while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // oprirea API-ului
        }
    }

    private async Task RuleazaOdataAsync(CancellationToken ct)
    {
        try
        {
            // DbContext-ul e scoped: fiecare rulare primește unul nou, ca o cerere HTTP
            await using var scope = scopuri.CreateAsyncScope();
            var actualizare = scope.ServiceProvider.GetRequiredService<IActualizareStatusuri>();

            var rezultat = await actualizare.RuleazaAsync(DateTime.UtcNow, ct);
            if (rezultat.Total > 0)
            {
                log.LogInformation("Jobul de statusuri: {Desfasurate} acțiuni trecute în DESFASURATA, {Nevalidate} în NEVALIDATA, {Reamintiri} reamintiri trimise",
                    rezultat.Desfasurate, rezultat.Nevalidate, rezultat.Reamintiri);
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            // o rulare eșuată nu oprește API-ul; se reîncearcă la următorul interval
            log.LogError(ex, "Jobul de statusuri a eșuat; se reîncearcă la următoarea rulare");
        }
    }
}
