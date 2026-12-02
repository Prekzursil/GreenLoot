using GreenLoot.Application.Auth;
using GreenLoot.Application.Common;
using GreenLoot.Domain.Audit;
using GreenLoot.Domain.Entities;
using GreenLoot.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace GreenLoot.Application.Joburi;

public class ActualizareStatusuri(IGreenLootDbContext db, IConturiService conturi) : IActualizareStatusuri
{
    public static readonly TimeSpan TermenValidare = TimeSpan.FromDays(7);

    public async Task<RezultatActualizare> RuleazaAsync(DateTime acum, CancellationToken ct = default)
    {
        // operațiile automate apar în jurnalul de audit cu autorul SISTEM
        var sistemId = await conturi.IdContSistemAsync(ct);
        var limitaValidare = acum - TermenValidare;

        var strategie = db.Database.CreateExecutionStrategy();
        return await strategie.ExecuteAsync(async () =>
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct);

            // rândurile rămân blocate până la commit, ca o anulare sau o validare făcută
            // în același moment să aștepte și să vadă statusul nou
            var terminate = await BlocheazaAsync(StatusActiune.APROBATA, acum, ct);
            foreach (var actiune in terminate)
            {
                actiune.Status = StatusActiune.DESFASURATA;
                db.Jurnalizeaza(sistemId, OperatiiAudit.ActiuneDesfasurata, EntitatiAudit.Actiune, actiune.Id,
                    new { sfarsit = actiune.Sfarsit.LaUtc() });
            }
            await db.SaveChangesAsync(ct);

            // după salvarea pasului anterior, ca o acțiune încheiată de mai mult de 7 zile
            // (de exemplu după ce serverul a fost oprit) să treacă prin ambele statusuri la aceeași rulare
            var expirate = await BlocheazaAsync(StatusActiune.DESFASURATA, limitaValidare, ct);
            foreach (var actiune in expirate)
            {
                actiune.Status = StatusActiune.NEVALIDATA;
                db.Jurnalizeaza(sistemId, OperatiiAudit.ActiuneNevalidata, EntitatiAudit.Actiune, actiune.Id,
                    new { sfarsit = actiune.Sfarsit.LaUtc(), termenZile = TermenValidare.Days });
            }
            await db.SaveChangesAsync(ct);

            await tx.CommitAsync(ct);
            return new RezultatActualizare(terminate.Count, expirate.Count);
        });
    }

    private Task<List<Actiune>> BlocheazaAsync(StatusActiune status, DateTime sfarsitPana, CancellationToken ct)
    {
        var statusText = status.ToString();
        return db.Actiuni
            .FromSql($"SELECT * FROM actiune WHERE status = {statusText} AND sfarsit <= {sfarsitPana} FOR UPDATE")
            .ToListAsync(ct);
    }
}
