using GreenLoot.Application.Auth;
using GreenLoot.Application.Common;
using GreenLoot.Application.Notificari;
using GreenLoot.Domain.Audit;
using GreenLoot.Domain.Entities;
using GreenLoot.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace GreenLoot.Application.Joburi;

public class ActualizareStatusuri(
    IGreenLootDbContext db,
    IConturiService conturi,
    INotificariService notificari,
    FusOrar? fusOrar = null) : IActualizareStatusuri
{
    public static readonly TimeSpan TermenValidare = TimeSpan.FromDays(7);

    // reamintirea merge la acțiunile aprobate care încep în următoarele 24 de ore (CF-V10)
    public static readonly TimeSpan FereastraReamintire = TimeSpan.FromHours(24);

    private readonly FusOrar fus = fusOrar ?? FusOrar.Prestabilit;

    public async Task<RezultatActualizare> RuleazaAsync(DateTime acum, CancellationToken ct = default)
    {
        // operațiile automate apar în jurnalul de audit cu autorul SISTEM
        var sistemId = await conturi.IdContSistemAsync(ct);
        var limitaValidare = acum - TermenValidare;

        return await Tranzactii.CuReincercareAsync(db, async token =>
        {
            // rândurile rămân blocate până la commit, ca o anulare sau o validare făcută
            // în același moment să aștepte și să vadă statusul nou
            var terminate = await BlocheazaAsync(StatusActiune.APROBATA, acum, token);
            foreach (var actiune in terminate)
            {
                actiune.Status = StatusActiune.DESFASURATA;
                db.Jurnalizeaza(sistemId, OperatiiAudit.ActiuneDesfasurata, EntitatiAudit.Actiune, actiune.Id,
                    new { sfarsit = actiune.Sfarsit.LaUtc() });
            }
            await db.SaveChangesAsync(token);

            // după salvarea pasului anterior, ca o acțiune încheiată de mai mult de 7 zile
            // (de exemplu după ce serverul a fost oprit) să treacă prin ambele statusuri la aceeași rulare
            var expirate = await BlocheazaAsync(StatusActiune.DESFASURATA, limitaValidare, token);
            foreach (var actiune in expirate)
            {
                actiune.Status = StatusActiune.NEVALIDATA;
                db.Jurnalizeaza(sistemId, OperatiiAudit.ActiuneNevalidata, EntitatiAudit.Actiune, actiune.Id,
                    new { sfarsit = actiune.Sfarsit.LaUtc(), termenZile = TermenValidare.Days });
            }

            // coordonatorul află din notificări că acțiunea lui așteaptă validarea, respectiv că termenul a trecut;
            // o acțiune trecută prin ambele statusuri la aceeași rulare primește doar notificarea finală
            var expirateIduri = expirate.Select(a => a.Id).ToHashSet();
            foreach (var actiune in terminate.Where(a => !expirateIduri.Contains(a.Id)))
            {
                notificari.Adauga(actiune.CoordonatorId, TipuriNotificare.ActiuneDesfasurata,
                    $"Acțiunea „{actiune.Titlu}” s-a încheiat; o poți valida {TermenValidare.Days} zile.", "/coordonator");
            }
            foreach (var actiune in expirate)
            {
                notificari.Adauga(actiune.CoordonatorId, TipuriNotificare.ActiuneNevalidata,
                    $"Acțiunea „{actiune.Titlu}” nu a fost validată în termen de {TermenValidare.Days} zile. " +
                    "Un administrator o mai poate valida.", "/coordonator");
            }
            await db.SaveChangesAsync(token);

            // reamintirea cu 24 de ore înainte de început; că a fost trimisă se vede în jurnal,
            // deci nu e nevoie de o coloană nouă (CF-V10)
            var reamintiri = await ReamintesteAsync(sistemId, acum, token);

            return new RezultatActualizare(terminate.Count, expirate.Count, reamintiri);
        }, ct);
    }

    private Task<List<Actiune>> BlocheazaAsync(StatusActiune status, DateTime sfarsitPana, CancellationToken ct)
    {
        var statusText = status.ToString();
        return db.Actiuni
            .FromSql($"SELECT * FROM actiune WHERE status = {statusText} AND sfarsit <= {sfarsitPana} FOR UPDATE")
            .ToListAsync(ct);
    }

    // acțiunile aprobate care încep în fereastra de reamintire; rândurile rămân blocate până la commit,
    // ca o anulare făcută în același moment să nu lase o reamintire pentru o acțiune anulată
    private Task<List<Actiune>> DeReamintitAsync(DateTime deLa, DateTime panaLa, CancellationToken ct)
    {
        var statusText = StatusActiune.APROBATA.ToString();
        return db.Actiuni
            .FromSql($"SELECT * FROM actiune WHERE status = {statusText} AND inceput > {deLa} AND inceput <= {panaLa} FOR UPDATE")
            .ToListAsync(ct);
    }

    // o singură reamintire pentru fiecare acțiune, către toți voluntarii înscriși. Marcatorul „reamintirea a
    // fost trimisă” e intrarea REAMINTIRE_ACTIUNE din jurnal, cu id-ul acțiunii. O acțiune fără niciun înscris
    // nu primește marcatorul: dacă cineva se înscrie până la început, primește reamintirea la următoarea rulare.
    private async Task<int> ReamintesteAsync(Guid sistemId, DateTime acum, CancellationToken ct)
    {
        var viitoare = await DeReamintitAsync(acum, acum.Add(FereastraReamintire), ct);
        if (viitoare.Count == 0)
        {
            return 0;
        }

        var iduri = viitoare.Select(a => a.Id.ToString()).ToList();
        var dejaReamintite = (await db.JurnalAudit
                .AsNoTracking()
                .Where(j => j.Operatie == OperatiiAudit.ReamintireActiune
                            && j.Entitate == EntitatiAudit.Actiune
                            && iduri.Contains(j.EntitateId))
                .Select(j => j.EntitateId)
                .ToListAsync(ct))
            .ToHashSet();

        var trimise = 0;
        foreach (var actiune in viitoare.Where(a => !dejaReamintite.Contains(a.Id.ToString())))
        {
            var voluntari = await db.Inscrieri
                .AsNoTracking()
                .Where(i => i.ActiuneId == actiune.Id && i.Status == StatusInscriere.INSCRIS)
                .Select(i => i.VoluntarId)
                .ToListAsync(ct);

            if (voluntari.Count == 0)
            {
                continue;
            }

            foreach (var voluntarId in voluntari)
            {
                notificari.Adauga(voluntarId, TipuriNotificare.ReamintireActiune,
                    $"Acțiunea „{actiune.Titlu}” la care ești înscris începe {fus.InLocal(actiune.Inceput):dd.MM.yyyy HH:mm}.",
                    $"/a/{actiune.Slug}");
            }

            db.Jurnalizeaza(sistemId, OperatiiAudit.ReamintireActiune, EntitatiAudit.Actiune, actiune.Id,
                new { inceput = actiune.Inceput, notificari = voluntari.Count });
            trimise += voluntari.Count;
        }

        if (trimise > 0)
        {
            await db.SaveChangesAsync(ct);
        }

        return trimise;
    }
}
