using GreenLoot.Application.Auth;
using GreenLoot.Application.Common;
using GreenLoot.Application.Moderare;
using GreenLoot.Application.Notificari;
using GreenLoot.Domain.Audit;
using GreenLoot.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace GreenLoot.Application.AdminConturi;

public class AdminConturiService(
    IGreenLootDbContext db,
    IConturiService conturi,
    INotificariService notificari,
    IStareContActuala stareCont) : IAdminConturiService
{
    // notificările despre propriul cont duc la pagina lui
    private const string LinkCont = "/cont";

    public async Task<PaginaUtilizatoriDto> ListaAsync(ListaUtilizatoriRequest cerere, CancellationToken ct = default)
    {
        var filtru = ReguliAdminConturi.ValideazaLista(cerere);
        var pagina = await conturi.CautaAsync(filtru, ct);

        // motivul suspendării nu are o coloană: e doar în jurnal, în ultima intrare de suspendare a contului
        var suspendate = pagina.Elemente
            .Where(c => c.Status == StatusUtilizator.SUSPENDAT)
            .Select(c => c.Id.ToString())
            .ToList();
        var motive = await db.UltimeleMotiveAsync(OperatiiAudit.SuspendareUtilizator, suspendate, ct);
        var acum = DateTimeOffset.UtcNow;

        return new PaginaUtilizatoriDto
        {
            Elemente = pagina.Elemente.Select(c => new UtilizatorListaDto
            {
                Id = c.Id,
                Email = c.Email,
                Nume = c.Nume,
                Prenume = c.Prenume,
                Rol = c.Rol.ToString(),
                Status = c.Status.ToString(),
                CreatLa = c.CreatLa.LaUtc(),
                BlocatPanaLa = c.BlocatPanaLa is { } sfarsit && sfarsit > acum ? sfarsit : null,
                AreParola = c.AreParola,
                MotivSuspendare = c.Status == StatusUtilizator.SUSPENDAT
                    ? motive.GetValueOrDefault(c.Id.ToString())
                    : null
            }).ToList(),
            Total = pagina.Total,
            Pag = filtru.Pag,
            PePagina = filtru.PePagina
        };
    }

    public Task<RezultatModerare> SuspendaAsync(Guid id, Guid adminId, string? motiv, CancellationToken ct = default)
    {
        ReguliAdminConturi.ValideazaMotivul(motiv);
        // regula de mai sus a refuzat o valoare lipsă, deci motivul are aici cel puțin un semn
        motiv = motiv!.Trim();

        return InDecizieAsync(id, async () =>
        {
            var cont = await conturi.BlocheazaContAsync(id, ct);
            var refuz = ReguliAdminConturi.VerificaSuspendarea(cont, adminId);
            if (refuz is not null)
            {
                return refuz;
            }

            var modificare = await conturi.SuspendaAsync(id);
            if (!modificare.Reusit)
            {
                return DinRefuz(modificare);
            }

            db.Jurnalizeaza(adminId, OperatiiAudit.SuspendareUtilizator, EntitatiAudit.Utilizator, id,
                new { motiv });
            notificari.Adauga(id, TipuriNotificare.ContSuspendat,
                $"Contul tău a fost suspendat de un administrator. Motiv: {motiv}", LinkCont);

            return RezultatModerare.Ok("Contul a fost suspendat.");
        }, ct);
    }

    public Task<RezultatModerare> ReactivazaAsync(Guid id, Guid adminId, CancellationToken ct = default) =>
        InDecizieAsync(id, async () =>
        {
            var cont = await conturi.BlocheazaContAsync(id, ct);
            var refuz = ReguliAdminConturi.VerificaReactivarea(cont);
            if (refuz is not null)
            {
                return refuz;
            }

            var modificare = await conturi.ReactivazaAsync(id);
            if (!modificare.Reusit)
            {
                return DinRefuz(modificare);
            }

            db.Jurnalizeaza(adminId, OperatiiAudit.ReactivareUtilizator, EntitatiAudit.Utilizator, id);
            notificari.Adauga(id, TipuriNotificare.ContReactivat,
                "Contul tău a fost reactivat. Te poți autentifica din nou.", LinkCont);

            return RezultatModerare.Ok("Contul a fost reactivat.");
        }, ct);

    public Task<RezultatModerare> DeblocheazaAsync(Guid id, Guid adminId, CancellationToken ct = default) =>
        InDecizieAsync(id, async () =>
        {
            var cont = await conturi.BlocheazaContAsync(id, ct);
            var refuz = ReguliAdminConturi.VerificaDeblocarea(cont, DateTimeOffset.UtcNow);
            if (refuz is not null)
            {
                return refuz;
            }

            var modificare = await conturi.DeblocheazaAsync(id);
            if (!modificare.Reusit)
            {
                return DinRefuz(modificare);
            }

            // în jurnal rămâne până când fusese blocat contul; pe nimeni nu mai anunță deblocarea
            db.Jurnalizeaza(adminId, OperatiiAudit.DeblocheazaUtilizator, EntitatiAudit.Utilizator, id,
                new { blocatPanaLa = cont!.BlocatPanaLa!.Value.UtcDateTime });

            return RezultatModerare.Ok("Contul a fost deblocat.");
        }, ct);

    public async Task<RezultatCuValoare<string>> ResetareParolaAsync(
        Guid id, Guid adminId, CancellationToken ct = default)
    {
        var parola = ParolaTemporara.Genereaza();

        var rezultat = await InDecizieAsync(id, async () =>
        {
            var cont = await conturi.BlocheazaContAsync(id, ct);
            var refuz = ReguliAdminConturi.VerificaResetareaParolei(cont, adminId);
            if (refuz is not null)
            {
                return refuz;
            }

            var modificare = await conturi.SeteazaParolaAsync(id, parola);
            if (!modificare.Reusit)
            {
                return DinRefuz(modificare);
            }

            // în jurnal și în notificare se spune că parola a fost resetată, dar parola însăși nu apare în ele
            db.Jurnalizeaza(adminId, OperatiiAudit.ResetareParolaAdmin, EntitatiAudit.Utilizator, id,
                new { email = cont!.Email });
            notificari.Adauga(id, TipuriNotificare.ParolaResetata,
                "Un administrator ți-a resetat parola. Parola temporară ți-a comunicat-o administratorul: " +
                "autentifică-te cu ea și schimb-o.", LinkCont);

            return RezultatModerare.Ok("Parola a fost resetată.");
        }, ct);

        return rezultat.Tip == TipRezultatModerare.Ok
            ? RezultatCuValoare<string>.Ok(parola)
            : RezultatCuValoare<string>.Refuzat(rezultat);
    }

    public async Task<RezultatCuValoare<AdministratorCreat>> CreazaAdministratorAsync(
        CreareAdministratorRequest cerere, Guid adminId, CancellationToken ct = default)
    {
        var erori = ReguliAdminConturi.EroriAdministrator(cerere);

        // orașul și unicitatea e-mailului se caută în baza de date, numai dacă restul câmpurilor sunt în regulă
        if (erori.Count == 0)
        {
            if (!await db.Orase.AnyAsync(o => o.Id == cerere.OrasId, ct))
            {
                erori[nameof(CreareAdministratorRequest.OrasId)] = ["Orașul ales nu există."];
            }
            else if (await conturi.ExistaEmailAsync(TexteleDinCerere(cerere).Email, ct))
            {
                erori[nameof(CreareAdministratorRequest.Email)] = ["Există deja un cont cu acest e-mail."];
            }
        }

        if (erori.Count > 0)
        {
            throw ReguliAdminConturi.DateInvalide(erori);
        }

        // textele cererii sunt de acum complete (o valoare lipsă a fost refuzată mai sus): luate curățate, o singură dată
        var (nume, prenume, email) = TexteleDinCerere(cerere);
        var parola = ParolaTemporara.Genereaza();

        return await Tranzactii.CuReincercareAsync(db, async token =>
        {
            var creare = await conturi.CreeazaAdministratorAsync(nume, prenume, email, cerere.OrasId, parola);

            // e-mailul a fost luat între verificare și creare (precondiția operației brute): același răspuns
            if (creare.EmailFolosit)
            {
                throw ReguliAdminConturi.DateInvalide(new Dictionary<string, string[]>
                {
                    [nameof(CreareAdministratorRequest.Email)] = ["Există deja un cont cu acest e-mail."]
                });
            }

            if (creare.Cont is null)
            {
                // Identity a refuzat e-mailul (de exemplu semne pe care nu le primește numele de autentificare):
                // eroarea e pe câmpul lui. O parolă temporară refuzată de reguli nu ține de cererea primită
                if (creare.EroriEmail.Count > 0)
                {
                    throw ReguliAdminConturi.DateInvalide(new Dictionary<string, string[]>
                    {
                        [nameof(CreareAdministratorRequest.Email)] = creare.EroriEmail.ToArray()
                    });
                }

                throw new InvalidOperationException(
                    $"Contul de administrator {email} nu a putut fi creat: {string.Join("; ", creare.EroriParola)}");
            }

            // în jurnal e e-mailul contului, nu parola temporară
            db.Jurnalizeaza(adminId, OperatiiAudit.CreareAdministrator, EntitatiAudit.Utilizator, creare.Cont.Id,
                new { email });
            await db.SaveChangesAsync(token);

            return RezultatCuValoare<AdministratorCreat>.Ok(new AdministratorCreat(creare.Cont.Id, email, parola));
        }, ct);
    }

    // salvează decizia, notificarea și intrarea din jurnal împreună, doar dacă decizia a fost acceptată; la o
    // reîncercare contextul e curățat, ca intrarea din jurnal și notificarea să nu se dubleze (CR-1.3)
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

    // o decizie asupra unui cont. Scrierea contului (prin Identity) și intrarea din jurnal merg pe aceeași
    // conexiune, în tranzacția asta: UserManager folosește contextul cererii (același GreenLootDbContext ca
    // IGreenLootDbContext), pe care Tranzactii deschide și tranzacția, iar commitul e numai după jurnal și
    // notificare. După commit starea contului iese din cache, deci schimbarea se aplică din prima cerere a
    // contului, nu în maximum 30 de secunde
    private async Task<RezultatModerare> InDecizieAsync(
        Guid id, Func<Task<RezultatModerare>> decizie, CancellationToken ct)
    {
        var rezultat = await InTranzactieAsync(decizie, ct);

        if (rezultat.Tip == TipRezultatModerare.Ok)
        {
            stareCont.Invalidateaza(id);
        }

        return rezultat;
    }

    // operația brută a refuzat: contul a dispărut sau starea i s-a schimbat între verificare și scriere.
    // O altă eroare de la Identity nu are ce face cu cererea administratorului, deci nu se ascunde într-un 409
    private static RezultatModerare DinRefuz(RezultatModificareCont modificare) => modificare.Eroare switch
    {
        EroareModificareCont.ContInexistent => RezultatModerare.Negasit(ReguliAdminConturi.ContNegasit),
        EroareModificareCont.Conflict => RezultatModerare.Conflict(
            "Datele contului au fost modificate între timp de altă cerere. Reîncarcă pagina și încearcă din nou."),
        _ => throw new InvalidOperationException(
            $"Operația pe cont a fost refuzată de Identity ({modificare.Eroare}): {string.Join("; ", modificare.Mesaje)}")
    };

    // textele unei cereri de administrator nou, fără spațiile de la capete. Se iau numai după ce EroriAdministrator
    // nu a găsit nicio eroare: o valoare lipsă e refuzată de ea, deci aici niciun text nu e null
    private static (string Nume, string Prenume, string Email) TexteleDinCerere(CreareAdministratorRequest cerere) =>
        (cerere.Nume!.Trim(), cerere.Prenume!.Trim(), cerere.Email!.Trim());
}
