using GreenLoot.Application.Auth;
using GreenLoot.Application.Common;
using GreenLoot.Application.Notificari;
using GreenLoot.Domain.Audit;
using GreenLoot.Domain.Entities;
using GreenLoot.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace GreenLoot.Application.Joburi;

public class ActualizareStatusuri(IGreenLootDbContext db, IConturiService conturi, INotificariService notificari)
    : IActualizareStatusuri
{
    public static readonly TimeSpan TermenValidare = TimeSpan.FromDays(7);

    // reamintirile din raport: voluntarilor cu 24 h înainte (E2), coordonatorului la 3 și la 6 zile după acțiune (CF-C07)
    public static readonly TimeSpan ReamintireInainte = TimeSpan.FromHours(24);
    private static readonly TimeSpan PrimaReamintireValidare = TimeSpan.FromDays(3);
    private static readonly TimeSpan ADouaReamintireValidare = TimeSpan.FromDays(6);

    public async Task<RezultatActualizare> RuleazaAsync(DateTime acum, CancellationToken ct = default)
    {
        // operațiile automate apar în jurnalul de audit cu autorul SISTEM
        var sistemId = await conturi.IdContSistemAsync(ct);
        var adminii = await conturi.IduriAdminiActiviAsync(ct);
        var limitaValidare = acum - TermenValidare;

        var strategie = db.Database.CreateExecutionStrategy();
        var rezultat = await strategie.ExecuteAsync(async () =>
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

                notificari.Adauga(actiune.CoordonatorId, TipNotificare.ActiuneIncheiata,
                    $"Acțiunea „{actiune.Titlu}” s-a încheiat. Valideaz-o în cel mult 7 zile, " +
                    "ca voluntarii să-și primească punctele.",
                    $"/coordonator/validare/{actiune.Id}");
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

                // E11: acțiunea o validează de acum administratorul
                notificari.Adauga(actiune.CoordonatorId, TipNotificare.ActiuneNevalidata,
                    $"Termenul de validare pentru „{actiune.Titlu}” a trecut. Acțiunea o validează acum administratorul.",
                    "/coordonator");
                foreach (var adminId in adminii)
                {
                    notificari.Adauga(adminId, TipNotificare.ActiuneNevalidata,
                        $"Acțiunea „{actiune.Titlu}” nu a fost validată în 7 zile și așteaptă validarea ta.",
                        "/admin/moderare");
                }
            }
            await db.SaveChangesAsync(ct);

            var reamintiri = await ReamintesteInscrisilorAsync(sistemId, acum, ct)
                + await ReamintesteValidareaAsync(sistemId, acum, ct);
            await db.SaveChangesAsync(ct);

            await tx.CommitAsync(ct);
            return new RezultatActualizare(terminate.Count, expirate.Count, reamintiri);
        });

        // e-mailurile pleacă doar după commit
        notificari.TrimiteEmailurile();
        return rezultat;
    }

    private Task<List<Actiune>> BlocheazaAsync(StatusActiune status, DateTime sfarsitPana, CancellationToken ct)
    {
        var statusText = status.ToString();
        return db.Actiuni
            .FromSql($"SELECT * FROM actiune WHERE status = {statusText} AND sfarsit <= {sfarsitPana} FOR UPDATE")
            .ToListAsync(ct);
    }

    // E2: fiecare voluntar înscris primește o reamintire, o singură dată, în ultimele 24 h dinaintea acțiunii
    private async Task<int> ReamintesteInscrisilorAsync(Guid sistemId, DateTime acum, CancellationToken ct)
    {
        var limita = acum + ReamintireInainte;
        var actiuni = await db.Actiuni
            .AsNoTracking()
            .Where(a => a.Status == StatusActiune.APROBATA && a.Inceput > acum && a.Inceput <= limita)
            .Select(a => new { a.Id, a.Titlu, a.Slug, Oras = a.Oras.Nume })
            .ToListAsync(ct);

        var trimise = 0;
        foreach (var a in actiuni)
        {
            if (await AFostReamintitaAsync(OperatiiAudit.ReamintireInscrisi, a.Id, ct))
            {
                continue;
            }

            var voluntari = await db.Inscrieri
                .Where(i => i.ActiuneId == a.Id && i.Status == StatusInscriere.INSCRIS)
                .Select(i => i.VoluntarId)
                .ToListAsync(ct);

            // fără înscriși nu se scrie nimic, ca cei care se înscriu mai târziu să primească reamintirea
            if (voluntari.Count == 0)
            {
                continue;
            }

            foreach (var voluntarId in voluntari)
            {
                notificari.Adauga(voluntarId, TipNotificare.ReamintireActiune,
                    $"Reamintire: „{a.Titlu}” ({a.Oras}) începe în mai puțin de 24 de ore. " +
                    "Verifică ora și punctul de întâlnire.",
                    $"/a/{a.Slug}", trimiteEmail: true);
            }

            db.Jurnalizeaza(sistemId, OperatiiAudit.ReamintireInscrisi, EntitatiAudit.Actiune, a.Id,
                new { inscrisi = voluntari.Count });
            trimise += voluntari.Count;
        }

        return trimise;
    }

    // CF-C07: coordonatorul primește câte o reamintire la 3 și la 6 zile după acțiune, cât timp n-a validat-o
    private async Task<int> ReamintesteValidareaAsync(Guid sistemId, DateTime acum, CancellationToken ct)
    {
        var limita = acum - PrimaReamintireValidare;
        var actiuni = await db.Actiuni
            .AsNoTracking()
            .Where(a => a.Status == StatusActiune.DESFASURATA && a.Sfarsit <= limita)
            .Select(a => new { a.Id, a.Titlu, a.Sfarsit, a.CoordonatorId })
            .ToListAsync(ct);

        var trimise = 0;
        foreach (var a in actiuni)
        {
            // după o oprire lungă a serverului pleacă doar reamintirea potrivită momentului
            var aDoua = a.Sfarsit <= acum - ADouaReamintireValidare;
            var operatie = aDoua ? OperatiiAudit.ReamintireValidare6 : OperatiiAudit.ReamintireValidare3;
            if (await AFostReamintitaAsync(operatie, a.Id, ct))
            {
                continue;
            }

            var mesaj = aDoua
                ? $"Termenul de validare pentru „{a.Titlu}” expiră în mai puțin de o zi. " +
                  "După aceea, acțiunea o validează administratorul."
                : $"Au trecut 3 zile de la „{a.Titlu}”. Mai ai 4 zile să validezi participarea voluntarilor.";

            notificari.Adauga(a.CoordonatorId, TipNotificare.ReamintireValidare, mesaj,
                $"/coordonator/validare/{a.Id}", trimiteEmail: true);
            db.Jurnalizeaza(sistemId, operatie, EntitatiAudit.Actiune, a.Id);
            trimise++;
        }

        return trimise;
    }

    // jurnalul ține minte reamintirile trimise, ca jobul (la câteva minute) să nu le repete
    private Task<bool> AFostReamintitaAsync(string operatie, Guid actiuneId, CancellationToken ct)
    {
        var id = actiuneId.ToString();
        return db.JurnalAudit.AnyAsync(j => j.Operatie == operatie
                                            && j.Entitate == EntitatiAudit.Actiune
                                            && j.EntitateId == id, ct);
    }
}
