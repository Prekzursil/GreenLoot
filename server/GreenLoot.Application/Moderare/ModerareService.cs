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
            notificari.Adauga(utilizatorId, TipuriNotificare.CerereAprobata,
                "Cererea ta de cont de coordonator a fost aprobată. Te poți autentifica și poți propune acțiuni.",
                "/coordonator");

            return RezultatModerare.Ok("Cererea a fost aprobată. Coordonatorul se poate autentifica.");
        }, ct);

    public Task<RezultatModerare> RespingeCoordonatorAsync(Guid utilizatorId, Guid adminId, string motiv,
        CancellationToken ct = default)
    {
        // respingerea cere un motiv; spațiile singure nu sunt un motiv (SEC-05, C4)
        if (string.IsNullOrWhiteSpace(motiv))
        {
            throw EroareRegulaAfaceri.Invalid("Motivul respingerii este obligatoriu.");
        }

        return InTranzactieAsync(async () =>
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
            notificari.Adauga(utilizatorId, TipuriNotificare.CerereRespinsa,
                $"Cererea ta de cont de coordonator a fost respinsă. Motiv: {motiv.Trim()}",
                "/cerere-coordonator");

            return RezultatModerare.Ok("Cererea a fost respinsă.");
        }, ct);
    }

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
            notificari.Adauga(actiune.CoordonatorId, TipuriNotificare.ActiuneAprobata,
                $"Acțiunea „{actiune.Titlu}” a fost aprobată și apare în lista publică.", "/coordonator");

            return RezultatModerare.Ok("Acțiunea a fost aprobată și apare în lista publică.");
        }, ct);

    public Task<RezultatModerare> RespingeActiuneAsync(Guid actiuneId, Guid adminId, string motiv,
        CancellationToken ct = default)
    {
        // respingerea cere un motiv; spațiile singure nu sunt un motiv (SEC-05, C4)
        if (string.IsNullOrWhiteSpace(motiv))
        {
            throw EroareRegulaAfaceri.Invalid("Motivul respingerii este obligatoriu.");
        }

        return InTranzactieAsync(async () =>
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
            notificari.Adauga(actiune.CoordonatorId, TipuriNotificare.ActiuneRespinsa,
                $"Acțiunea „{actiune.Titlu}” a fost respinsă. Motiv: {motiv.Trim()}", "/coordonator");

            return RezultatModerare.Ok("Acțiunea a fost respinsă.");
        }, ct);
    }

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

    // acțiunile publicate direct (raport, CF-A02): cele aprobate care nu au început la care cea mai nouă dintre
    // intrările de publicare directă și de aprobare prin moderare din jurnal e publicarea directă. Lista
    // administratorului, care le poate retrage
    public async Task<IReadOnlyList<ActiunePublicataDirectDto>> ActiuniPublicateDirectAsync(CancellationToken ct = default)
    {
        var acum = DateTime.UtcNow;
        var actiuni = await db.Actiuni
            .AsNoTracking()
            .Where(a => a.Status == StatusActiune.APROBATA && a.Inceput > acum)
            .OrderBy(a => a.Inceput)
            .ThenBy(a => a.Id)
            .Select(a => new
            {
                a.Id,
                a.Titlu,
                a.Slug,
                a.Inceput,
                a.Sfarsit,
                a.CoordonatorId,
                Institutie = a.Coordonator.Institutie.Denumire,
                NrInscrisi = a.Inscrieri.Count(i => i.Status == StatusInscriere.INSCRIS)
            })
            .ToListAsync(ct);

        // publicarea directă nu are o coloană: o arată jurnalul, unde hotărăște cea mai nouă dintre publicarea
        // directă și aprobarea prin moderare; data ei e data publicării
        var publicateLa = await db.PublicarileDirecteAsync(actiuni.Select(a => a.Id.ToString()).ToList(), ct);

        var listate = actiuni.Where(a => publicateLa.ContainsKey(a.Id.ToString())).ToList();
        var coordonatori = await conturi.DateConturiAsync(listate.Select(a => a.CoordonatorId).ToList(), ct);

        return listate.Select(a =>
        {
            coordonatori.TryGetValue(a.CoordonatorId, out var cont);
            return new ActiunePublicataDirectDto
            {
                Id = a.Id,
                Titlu = a.Titlu,
                Slug = a.Slug,
                Inceput = a.Inceput.LaUtc(),
                Sfarsit = a.Sfarsit.LaUtc(),
                CoordonatorId = a.CoordonatorId,
                CoordonatorNume = cont?.Nume ?? "",
                CoordonatorPrenume = cont?.Prenume ?? "",
                Institutie = a.Institutie,
                NrInscrisi = a.NrInscrisi,
                PublicataLa = publicateLa[a.Id.ToString()]
            };
        }).ToList();
    }

    // toți coordonatorii cu cererea aprobată, cu rangul și cu permisiunea de a publica direct
    public async Task<IReadOnlyList<CoordonatorAdminDto>> CoordonatoriAsync(CancellationToken ct = default)
    {
        var profiluri = await db.ProfiluriCoordonator
            .AsNoTracking()
            .Where(p => p.StatusCerere == StatusCerereCoordonator.APROBAT)
            .Select(p => new { p.UtilizatorId, Institutie = p.Institutie.Denumire, p.PoatePublicaDirect })
            .ToListAsync(ct);

        // numele sunt în conturi; un cont șters sau suspendat rămâne în listă, ca să i se poată lua permisiunea: a
        // lua se poate la orice stare a contului, a da numai la un cont de coordonator activ (ReguliModerare)
        var iduri = profiluri.Select(p => p.UtilizatorId).ToList();
        var conturiCoordonatori = await conturi.DateConturiAsync(iduri, ct);
        var ranguri = await db.RanguriAsync(iduri, ct);

        return profiluri
            .Where(p => conturiCoordonatori.ContainsKey(p.UtilizatorId))
            .Select(p =>
            {
                var cont = conturiCoordonatori[p.UtilizatorId];
                return new CoordonatorAdminDto
                {
                    UtilizatorId = p.UtilizatorId,
                    Nume = cont.Nume,
                    Prenume = cont.Prenume,
                    Email = cont.Email,
                    Institutie = p.Institutie,
                    Rang = InterogariCoordonatori.CaText(ranguri, p.UtilizatorId),
                    PoatePublicaDirect = p.PoatePublicaDirect
                };
            })
            .OrderBy(c => c.Nume, StringComparer.OrdinalIgnoreCase)
            .ThenBy(c => c.Prenume, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public Task<RezultatModerare> SeteazaPublicareDirectaAsync(
        Guid utilizatorId, Guid adminId, bool? permite, CancellationToken ct = default)
    {
        ReguliModerare.VerificaPermite(permite);
        var valoare = permite!.Value;

        return InTranzactieAsync(async () =>
        {
            var profil = await BlocheazaCerereaAsync(utilizatorId, ct);
            var cont = profil is null ? null : await conturi.ProfilContAsync(utilizatorId, ct);
            var refuz = ReguliModerare.VerificaPermisiunea(profil, cont, valoare);
            if (refuz is not null)
            {
                return refuz;
            }

            // permisiunea e o decizie a administratorului: se vede în jurnal, iar coordonatorul află din notificare
            profil!.PoatePublicaDirect = valoare;
            db.Jurnalizeaza(adminId, OperatiiAudit.SchimbarePermisiunePublicareDirecta, EntitatiAudit.ProfilCoordonator,
                utilizatorId, new { permite = valoare });
            notificari.Adauga(utilizatorId,
                valoare ? TipuriNotificare.PublicareDirectaAcordata : TipuriNotificare.PublicareDirectaRevocata,
                valoare ? MesajPermisiuneAcordata : MesajPermisiuneRevocata(null), "/coordonator");

            return RezultatModerare.Ok(valoare
                ? "Coordonatorul poate publica acțiuni direct, fără moderare."
                : "Coordonatorul nu mai poate publica acțiuni direct.");
        }, ct);
    }

    public Task<RezultatModerare> RetrageActiuneAsync(Guid actiuneId, Guid adminId, string? motiv, CancellationToken ct = default)
    {
        ReguliModerare.VerificaMotivulRetragerii(motiv);
        // regula de mai sus a refuzat o valoare lipsă, deci motivul are aici cel puțin un semn
        motiv = motiv!.Trim();

        return InTranzactieAsync(async () =>
        {
            var actiune = await BlocheazaActiuneaAsync(actiuneId, ct);
            var refuz = ReguliModerare.VerificaRetragerea(actiune, DateTime.UtcNow);
            if (refuz is not null)
            {
                return refuz;
            }

            // publicarea directă nu are o coloană: o arată jurnalul, cu aceeași regulă ca în lista de mai sus. O
            // acțiune publicată direct, retrasă, corectată și aprobată apoi prin moderare nu mai e publicată direct
            var publicataDirect = (await db.PublicarileDirecteAsync([actiuneId.ToString()], ct))
                .ContainsKey(actiuneId.ToString());

            // ca la o respingere: acțiunea iese din lista publică, iar coordonatorul o poate corecta și trimite din nou
            actiune!.Status = StatusActiune.RESPINSA;

            // înscrierile active se anulează și fiecare voluntar află din notificare. Rândurile se citesc și rămân
            // blocate până la commit, ca la validare, dar blocajul nu le apără de retragerea voluntarului: azi
            // InscrieriService.RetrageAsync nu are nici tranzacție, nici blocaj, deci una aflată atunci în curs poate
            // scrie după commitul retragerii și poate lăsa înscrierea RETRAS în loc de ANULAT (inactivă în ambele
            // cazuri). Blocajul ei se adaugă în sarcina de întărire. Punctele și fiabilitatea nu se scriu
            var inscris = StatusInscriere.INSCRIS.ToString();
            var inscrieri = await db.Inscrieri
                .FromSql($"SELECT * FROM inscriere WHERE actiune_id = {actiuneId} AND status = {inscris} FOR UPDATE")
                .ToListAsync(ct);
            foreach (var inscriere in inscrieri)
            {
                inscriere.Status = StatusInscriere.ANULAT;
                notificari.Adauga(inscriere.VoluntarId, TipuriNotificare.ActiuneRetrasa,
                    $"Acțiunea „{actiune.Titlu}”, la care erai înscris, a fost retrasă de un administrator. Motiv: {motiv}",
                    $"/a/{actiune.Slug}");
            }

            // o acțiune publicată direct și retrasă îi ia coordonatorului permisiunea de a publica direct, dacă o mai
            // avea. Profilul lui se blochează și el, ca retragerea să nu se suprapună cu o decizie a administratorului
            var profil = publicataDirect ? await BlocheazaCerereaAsync(actiune.CoordonatorId, ct) : null;
            var efecte = ReguliModerare.EfecteleRetragerii(
                inscrieri.Count, publicataDirect, profil?.PoatePublicaDirect == true);
            if (efecte.RevocaPermisiunea)
            {
                profil!.PoatePublicaDirect = false;
                db.Jurnalizeaza(adminId, OperatiiAudit.SchimbarePermisiunePublicareDirecta, EntitatiAudit.ProfilCoordonator,
                    profil.UtilizatorId, new { permite = false, actiuneId });
                notificari.Adauga(profil.UtilizatorId, TipuriNotificare.PublicareDirectaRevocata,
                    MesajPermisiuneRevocata(actiune.Titlu), "/coordonator");
            }

            notificari.Adauga(actiune.CoordonatorId, TipuriNotificare.ActiuneRetrasa,
                $"Acțiunea „{actiune.Titlu}” a fost retrasă de un administrator și a ieșit din lista publică. Motiv: {motiv}",
                "/coordonator");

            db.Jurnalizeaza(adminId, OperatiiAudit.RetragereActiuneAdmin, EntitatiAudit.Actiune, actiuneId,
                new { motiv, inscrieriAnulate = efecte.InscrieriAnulate, publicareDirecta = efecte.PublicareDirecta });

            return RezultatModerare.Ok(efecte.RevocaPermisiunea
                ? "Acțiunea a fost retrasă, iar coordonatorul a pierdut permisiunea de a publica direct."
                : "Acțiunea a fost retrasă.");
        }, ct);
    }

    // notificările despre permisiunea de a publica direct. Acordarea se aplică împreună cu rangul „Păzitor al pădurii”
    // (ReguliPublicareDirecta), deci coordonatorul află și condiția; la revocarea prin retragere se spune și care a fost acțiunea
    private const string MesajPermisiuneAcordata =
        "Un administrator ți-a dat permisiunea de a publica acțiuni direct, fără moderare. " +
        "Se aplică împreună cu rangul „Păzitor al pădurii”: fără el, acțiunile tale trec mai departe prin moderare.";

    private static string MesajPermisiuneRevocata(string? actiuneRetrasa) => actiuneRetrasa is null
        ? "Un administrator ți-a luat permisiunea de a publica acțiuni direct. De acum acțiunile tale trec prin moderare."
        : $"Acțiunea „{actiuneRetrasa}” a fost publicată direct și a fost retrasă de un administrator. " +
          "Prin urmare ți-a fost luată permisiunea de a publica acțiuni direct: de acum acțiunile tale trec prin moderare.";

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

    // salvează decizia, notificarea și intrarea din jurnal împreună, doar dacă decizia a fost acceptată;
    // la o reîncercare contextul e curățat, ca intrarea din jurnal și notificarea să nu se dubleze (CR-1.3)
    private Task<RezultatModerare> InTranzactieAsync(Func<Task<RezultatModerare>> decizie, CancellationToken ct) =>
        Tranzactii.CuReincercareAsync(db, async token =>
        {
            var rezultat = await decizie();
            if (rezultat.Tip == TipRezultatModerare.Ok)
            {
                await db.SaveChangesAsync(token);
            }

            return rezultat;
        }, ct);
}
