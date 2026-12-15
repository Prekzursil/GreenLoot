using GreenLoot.Application.Auth;
using GreenLoot.Application.Common;
using GreenLoot.Application.Notificari;
using GreenLoot.Domain.Audit;
using GreenLoot.Domain.Entities;
using GreenLoot.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace GreenLoot.Application.Moderare;

public class ModerareService(IGreenLootDbContext db, IConturiService conturi, INotificariService notificari) : IModerareService
{
    public async Task<IReadOnlyList<CerereCoordonatorDto>> CereriCoordonatorAsync(CancellationToken ct = default)
    {
        var cereri = await db.ProfiluriCoordonator
            .AsNoTracking()
            .Where(p => p.StatusCerere == StatusCerereCoordonator.IN_ASTEPTARE)
            .Select(p => new { p.UtilizatorId, Institutie = p.Institutie.Denumire, p.Institutie.Acreditata })
            .ToListAsync(ct);

        var conturiCereri = await conturi.DateConturiAsync(cereri.Select(c => c.UtilizatorId).ToList(), ct);

        var iduriOrase = conturiCereri.Values.Select(c => c.OrasId).Distinct().ToList();
        var orase = await db.Orase
            .AsNoTracking()
            .Where(o => iduriOrase.Contains(o.Id))
            .ToDictionaryAsync(o => o.Id, o => o.Nume, ct);

        // după o retrimitere, data cererii e data retrimiterii, nu data contului
        var retrimiteri = await db.UltimeleDateAsync(OperatiiAudit.RetrimitereCoordonator,
            cereri.Select(c => c.UtilizatorId.ToString()).ToList(), ct);

        return cereri
            .Where(c => conturiCereri.TryGetValue(c.UtilizatorId, out var cont) && cont.Status != StatusUtilizator.STERS)
            .Select(c =>
            {
                var cont = conturiCereri[c.UtilizatorId];
                var creatLa = cont.CreatLa.LaUtc();
                var dataCererii = retrimiteri.TryGetValue(c.UtilizatorId.ToString(), out var retrimisa) && retrimisa > creatLa
                    ? retrimisa
                    : creatLa;
                return new CerereCoordonatorDto
                {
                    UtilizatorId = c.UtilizatorId,
                    Nume = cont.Nume,
                    Prenume = cont.Prenume,
                    Email = cont.Email,
                    Oras = orase.GetValueOrDefault(cont.OrasId, ""),
                    Institutie = c.Institutie,
                    InstitutieAcreditata = c.Acreditata,
                    DataCererii = dataCererii
                };
            })
            .OrderBy(c => c.DataCererii)
            .ToList();
    }

    public Task<RezultatModerare> AprobaCoordonatorAsync(Guid utilizatorId, Guid adminId, CancellationToken ct = default) =>
        InTranzactieAsync(async () =>
        {
            var profil = await BlocheazaCerereaAsync(utilizatorId, ct);
            var refuz = VerificaCererea(profil);
            if (refuz is not null)
            {
                return refuz;
            }

            profil!.StatusCerere = StatusCerereCoordonator.APROBAT;
            profil.AprobatDeId = adminId;
            db.Jurnalizeaza(adminId, OperatiiAudit.AprobareCoordonator, EntitatiAudit.ProfilCoordonator, utilizatorId);

            // până la aprobare contul nu se poate autentifica, deci rezultatul vine și pe e-mail
            notificari.Adauga(utilizatorId, TipNotificare.CerereAprobata,
                "Cererea ta de cont de coordonator a fost aprobată. Te poți autentifica și poți propune acțiuni.",
                "/coordonator", trimiteEmail: true);

            return RezultatModerare.Ok("Cererea a fost aprobată. Coordonatorul se poate autentifica.");
        }, ct);

    public Task<RezultatModerare> RespingeCoordonatorAsync(Guid utilizatorId, Guid adminId, string motiv,
        CancellationToken ct = default) =>
        InTranzactieAsync(async () =>
        {
            var profil = await BlocheazaCerereaAsync(utilizatorId, ct);
            var refuz = VerificaCererea(profil);
            if (refuz is not null)
            {
                return refuz;
            }

            profil!.StatusCerere = StatusCerereCoordonator.RESPINS;
            profil.AprobatDeId = null;
            db.Jurnalizeaza(adminId, OperatiiAudit.RespingereCoordonator, EntitatiAudit.ProfilCoordonator, utilizatorId,
                new { motiv = motiv.Trim() });

            // solicitantul respins nu se poate autentifica: află rezultatul doar pe e-mail
            notificari.Adauga(utilizatorId, TipNotificare.CerereRespinsa,
                $"Cererea ta de cont de coordonator a fost respinsă. Motiv: {CuPunct(motiv)} " +
                "Poți trimite o cerere nouă cu același e-mail și aceeași parolă.",
                "/cerere-coordonator", trimiteEmail: true);

            return RezultatModerare.Ok("Cererea a fost respinsă.");
        }, ct);

    public async Task<IReadOnlyList<ActiunePropusaDto>> ActiuniPropuseAsync(CancellationToken ct = default)
    {
        var actiuni = await db.Actiuni
            .AsNoTracking()
            .Where(a => a.Status == StatusActiune.PROPUSA)
            .OrderBy(a => a.Inceput)
            .Select(a => new ActiunePropusaDto
            {
                Id = a.Id,
                Titlu = a.Titlu,
                Descriere = a.Descriere,
                Instructiuni = a.Instructiuni,
                Echipament = a.Echipament,
                Tinuta = a.Tinuta,
                Oras = a.Oras.Nume,
                Regiune = a.Oras.Regiune.Nume,
                Lat = a.Lat,
                Lng = a.Lng,
                Inceput = a.Inceput,
                Sfarsit = a.Sfarsit,
                NrLocuri = a.NrLocuri,
                Materiale = a.Materiale.Select(m => m.Material.Denumire).ToList(),
                Organizatie = a.Coordonator.Institutie.Denumire,
                CoordonatorId = a.CoordonatorId,
                CreataLa = a.CreataLa
            })
            .ToListAsync(ct);

        var coordonatori = await conturi.DateConturiAsync(actiuni.Select(a => a.CoordonatorId).ToList(), ct);
        foreach (var a in actiuni)
        {
            a.Inceput = a.Inceput.LaUtc();
            a.Sfarsit = a.Sfarsit.LaUtc();
            a.CreataLa = a.CreataLa.LaUtc();
            if (coordonatori.TryGetValue(a.CoordonatorId, out var cont))
            {
                a.Coordonator = $"{cont.Prenume} {cont.Nume}";
                a.CoordonatorEmail = cont.Email;
            }
        }

        return actiuni;
    }

    public Task<RezultatModerare> AprobaActiuneAsync(Guid actiuneId, Guid adminId, CancellationToken ct = default) =>
        InTranzactieAsync(async () =>
        {
            var actiune = await BlocheazaActiuneaAsync(actiuneId, ct);
            var refuz = VerificaActiunea(actiune);
            if (refuz is not null)
            {
                return refuz;
            }

            // o acțiune începută nu ar mai apărea în lista publică, iar jobul ar trece-o direct în DESFASURATA
            if (actiune!.Inceput <= DateTime.UtcNow)
            {
                return RezultatModerare.Conflict("Acțiunea a început deja și nu mai poate fi aprobată. O poți respinge.");
            }

            actiune.Status = StatusActiune.APROBATA;
            db.Jurnalizeaza(adminId, OperatiiAudit.AprobareActiune, EntitatiAudit.Actiune, actiuneId);

            notificari.Adauga(actiune.CoordonatorId, TipNotificare.ActiuneAprobata,
                $"Acțiunea „{actiune.Titlu}” a fost aprobată și apare în lista publică.",
                $"/a/{actiune.Slug}");

            return RezultatModerare.Ok("Acțiunea a fost aprobată și apare în lista publică.");
        }, ct);

    public Task<RezultatModerare> RespingeActiuneAsync(Guid actiuneId, Guid adminId, string motiv,
        CancellationToken ct = default) =>
        InTranzactieAsync(async () =>
        {
            var actiune = await BlocheazaActiuneaAsync(actiuneId, ct);
            var refuz = VerificaActiunea(actiune);
            if (refuz is not null)
            {
                return refuz;
            }

            actiune!.Status = StatusActiune.RESPINSA;
            db.Jurnalizeaza(adminId, OperatiiAudit.RespingereActiune, EntitatiAudit.Actiune, actiuneId,
                new { motiv = motiv.Trim() });

            notificari.Adauga(actiune.CoordonatorId, TipNotificare.ActiuneRespinsa,
                $"Acțiunea „{actiune.Titlu}” a fost respinsă. Motiv: {CuPunct(motiv)} O poți modifica și retrimite.",
                $"/coordonator/actiune/{actiune.Id}/modifica");

            return RezultatModerare.Ok("Acțiunea a fost respinsă.");
        }, ct);

    public async Task<IReadOnlyList<ActiuneNevalidataDto>> ActiuniNevalidateAsync(CancellationToken ct = default)
    {
        var actiuni = await db.Actiuni
            .AsNoTracking()
            .Where(a => a.Status == StatusActiune.NEVALIDATA)
            .OrderByDescending(a => a.Sfarsit)
            .Select(a => new ActiuneNevalidataDto
            {
                Id = a.Id,
                Titlu = a.Titlu,
                Oras = a.Oras.Nume,
                Inceput = a.Inceput,
                Sfarsit = a.Sfarsit,
                Organizatie = a.Coordonator.Institutie.Denumire,
                CoordonatorId = a.CoordonatorId,
                Participanti = a.Inscrieri.Count(i =>
                    i.Status == StatusInscriere.INSCRIS || i.Status == StatusInscriere.PREZENT_NEVALIDAT)
            })
            .ToListAsync(ct);

        var coordonatori = await conturi.DateConturiAsync(actiuni.Select(a => a.CoordonatorId).ToList(), ct);
        foreach (var a in actiuni)
        {
            a.Inceput = a.Inceput.LaUtc();
            a.Sfarsit = a.Sfarsit.LaUtc();
            if (coordonatori.TryGetValue(a.CoordonatorId, out var cont))
            {
                a.Coordonator = $"{cont.Prenume} {cont.Nume}";
                a.CoordonatorEmail = cont.Email;
            }
        }

        return actiuni;
    }

    // rândul rămâne blocat până la commit, ca două decizii simultane să nu treacă amândouă
    private async Task<ProfilCoordonator?> BlocheazaCerereaAsync(Guid utilizatorId, CancellationToken ct) =>
        (await db.ProfiluriCoordonator
            .FromSql($"SELECT * FROM profil_coordonator WHERE utilizator_id = {utilizatorId} FOR UPDATE")
            .ToListAsync(ct))
        .SingleOrDefault();

    private async Task<Actiune?> BlocheazaActiuneaAsync(Guid actiuneId, CancellationToken ct) =>
        (await db.Actiuni
            .FromSql($"SELECT * FROM actiune WHERE id = {actiuneId} FOR UPDATE")
            .ToListAsync(ct))
        .SingleOrDefault();

    private static RezultatModerare? VerificaCererea(ProfilCoordonator? profil) => profil?.StatusCerere switch
    {
        null => RezultatModerare.Negasit("Cererea nu a fost găsită."),
        StatusCerereCoordonator.IN_ASTEPTARE => null,
        StatusCerereCoordonator.APROBAT => RezultatModerare.Conflict("Cererea a fost deja aprobată."),
        _ => RezultatModerare.Conflict("Cererea a fost deja respinsă.")
    };

    private static RezultatModerare? VerificaActiunea(Actiune? actiune) => actiune?.Status switch
    {
        null => RezultatModerare.Negasit("Acțiunea nu a fost găsită."),
        StatusActiune.PROPUSA => null,
        StatusActiune.APROBATA => RezultatModerare.Conflict("Acțiunea a fost deja aprobată."),
        StatusActiune.RESPINSA => RezultatModerare.Conflict("Acțiunea a fost deja respinsă."),
        _ => RezultatModerare.Conflict("Acțiunea nu mai așteaptă moderarea.")
    };

    // motivul scris de admin devine o propoziție în mesajul notificării
    private static string CuPunct(string text)
    {
        var t = text.Trim();
        return t.EndsWith('.') || t.EndsWith('!') || t.EndsWith('?') ? t : t + ".";
    }

    // salvează decizia, intrarea din jurnal și notificarea împreună, doar dacă decizia a fost acceptată
    private async Task<RezultatModerare> InTranzactieAsync(Func<Task<RezultatModerare>> decizie, CancellationToken ct)
    {
        var strategie = db.Database.CreateExecutionStrategy();
        var salvat = await strategie.ExecuteAsync(async () =>
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct);

            var rezultat = await decizie();
            if (rezultat.Tip == TipRezultatModerare.Ok)
            {
                await db.SaveChangesAsync(ct);
                await tx.CommitAsync(ct);
            }

            return rezultat;
        });

        // e-mailurile pleacă doar după commit
        if (salvat.Tip == TipRezultatModerare.Ok)
        {
            notificari.TrimiteEmailurile();
        }

        return salvat;
    }
}
