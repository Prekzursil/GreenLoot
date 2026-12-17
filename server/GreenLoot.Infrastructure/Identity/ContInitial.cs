using GreenLoot.Application.AdminConturi;
using GreenLoot.Application.Common;
using GreenLoot.Domain.Audit;
using GreenLoot.Domain.Enums;
using GreenLoot.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace GreenLoot.Infrastructure.Identity;

// Primul administrator al unei baze de date fără niciunul: o instalare pornită fără date demo nu poate face
// din aplicație niciun administrator, pentru că o cerere de coordonator are nevoie de aprobarea unuia. Când
// sunt date amândouă setările (Admin:Email și Admin:Parola) și nu există încă un cont cu adresa dată, îl
// creează. Datele demo își fac propriul administrator; cu amândouă setările, cel configurat se adaugă lângă el.
// Îl cheamă pornirea API-ului, după migrări și după datele demo (Program.cs).
// Parola nu se scrie niciodată în loguri și nici în jurnal.
// Crearea lasă o intrare în jurnalul de audit, cu autorul contul tehnic SISTEM, scrisă în aceeași tranzacție
// cu contul: ajung împreună în baza de date sau deloc.
public static class ContInitial
{
    public const string CheieEmail = "Admin:Email";
    public const string CheieParola = "Admin:Parola";

    // numele administratorului configurat: persoana și-l poate schimba din pagina contului
    private const string Nume = "GreenLoot";
    private const string Prenume = "Administrator";

    // cele două setări curățate: amândouă sau niciunul. Adresa pierde spațiile de la capete, ca la înregistrare;
    // parola rămâne exact cum a fost dată; o valoare goală (de exemplu o variabilă de mediu dată fără valoare)
    // înseamnă „nesetat”. Când e dată numai una, pornirea eșuează cu un mesaj care le numește pe amândouă
    public static (string? Email, string? Parola) Setarile(string? email, string? parola)
    {
        email = string.IsNullOrWhiteSpace(email) ? null : email.Trim();
        parola = string.IsNullOrWhiteSpace(parola) ? null : parola;

        if ((email is null) != (parola is null))
        {
            throw new InvalidOperationException(
                $"{CheieEmail} și {CheieParola} se dau împreună sau niciunul: primul administrator are nevoie de amândouă.");
        }

        return (email, parola);
    }

    // creează administratorul configurat dacă mai lipsește; fără amândouă setările nu face nimic, doar
    // avertizează când baza de date nu are niciun administrator
    public static async Task AsiguraAsync(
        IServiceProvider servicii, (string? Email, string? Parola) setari, CancellationToken ct = default)
    {
        var useri = servicii.GetRequiredService<UserManager<ApplicationUser>>();
        var log = servicii.GetRequiredService<ILoggerFactory>().CreateLogger(nameof(ContInitial));
        var db = servicii.GetRequiredService<IGreenLootDbContext>();
        var (email, parola) = Setarile(setari.Email, setari.Parola);

        // fără amândouă setările: un administrator configurat nu se poate face. Dacă baza de date nu are
        // niciunul, instalația rămâne fără și se spune o singură dată, la fiecare pornire, ca lipsa să nu
        // treacă neobservată (Setarile le dă pe amândouă sau pe niciuna)
        if (email is null || parola is null)
        {
            if (!await useri.Users.AnyAsync(u => u.Rol == RolUtilizator.ADMIN, ct))
            {
                log.LogWarning(
                    "Baza de date nu are niciun administrator și nu s-au dat {CheieEmail} și {CheieParola}: " +
                    "nimeni nu se poate autentifica ca administrator.", CheieEmail, CheieParola);
            }

            return;
        }

        // administratorul configurat există deja (o pornire de după crearea lui): nu se mai face nimic
        if (await useri.FindByEmailAsync(email) is { } existent)
        {
            // adresa aparține unui cont care nu e administrator: configurarea nu se poate aplica, iar prin ea
            // contul acela nu devine administrator
            if (existent.Rol != RolUtilizator.ADMIN)
            {
                throw new InvalidOperationException(
                    $"{CheieEmail} este adresa unui cont care nu are rolul de administrator.");
            }

            return;
        }

        // adresa trebuie să fie bine formatată, ca la un cont nou, iar parola nu poate fi cea publicată cândva
        // în README, chiar dacă cineva o setează aici (la fel refuză și datele demo)
        if (ReguliAdminConturi.EroareEmail(email) is { } eroareAdresa)
        {
            throw new InvalidOperationException($"{CheieEmail}: {eroareAdresa}");
        }

        if (DateDemo.EsteAmprentaParoleiPublicata(parola))
        {
            throw new InvalidOperationException(
                $"{CheieParola} este parola demo care a fost publicată în README: alege alta, care respectă politica.");
        }

        // contul și intrarea din jurnal ajung în baza de date împreună sau deloc: aceeași tranzacție. Autorul
        // din jurnal e contul tehnic SISTEM, ca la orice operație pe care nu a făcut-o un om din aplicație. La a
        // doua încercare contextul e curățat (Tranzactii), de aceea contul se construiește abia aici, nu înainte
        await Tranzactii.CuReincercareAsync(db, async token =>
        {
            var idSistem = await ContTehnic.AsiguraAsync(servicii, token);
            var cont = await CreeazaAdministratorAsync(useri, email, parola);

            // în jurnal e adresa contului, nu parola: metoda nu primește nicio parolă
            JurnalizeazaCrearea(db, idSistem, cont.Id, email);
            await db.SaveChangesAsync(token);
            return 0;
        }, ct);

        // nici adresa și nici parola nu apar în log: doar că administratorul s-a creat și din ce setări
        log.LogInformation("Primul administrator a fost creat din {CheieEmail} și {CheieParola}.", CheieEmail, CheieParola);
    }

    // intrarea din jurnal a administratorului creat la pornire: operația prin care trece orice administrator nou
    // (cea a creării făcute de un administrator din aplicație), entitatea utilizator cu id-ul contului nou, iar în
    // detalii adresa contului și faptul că l-a creat pornirea. Nu primește nicio parolă, deci niciuna nu poate
    // ajunge în jurnal prin ea
    public static void JurnalizeazaCrearea(IGreenLootDbContext db, Guid idSistem, Guid idCont, string email)
    {
        db.Jurnalizeaza(idSistem, OperatiiAudit.CreareAdministrator, EntitatiAudit.Utilizator, idCont,
            new { email, laPornire = true });
    }

    // creează contul administratorului prin Identity, cu parola aleasă de operator; aruncă, fără să spună parola,
    // dacă Identity îl refuză
    private static async Task<ApplicationUser> CreeazaAdministratorAsync(
        UserManager<ApplicationUser> useri, string email, string parola)
    {
        // ca un cont creat de administrator (ConturiService.CreeazaAdministratorAsync), dar cu parola aleasă de
        // operator: e-mailul confirmat, fără consimțământ și cu ștampa nemarcată pe care Identity o scrie la
        // creare (parola a fost aleasă de operator, deci nu trebuie schimbată). Orașul 1 (București) există în
        // orice instalare: îl inserează migrarea inițială
        var cont = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            UserName = email,
            Email = email,
            EmailConfirmed = true,
            Nume = Nume,
            Prenume = Prenume,
            Rol = RolUtilizator.ADMIN,
            OrasId = 1,
            ConsimtamantLa = null
        };

        // parola trece prin aceleași reguli ca la înregistrare (validatorii de parolă ai Identity-ului), înainte
        // ca rândul contului să fie scris
        var rezultat = await useri.CreateAsync(cont, parola);

        if (!rezultat.Succeeded)
        {
            // descrierile erorilor Identity nu conțin parola
            var erori = string.Join("; ", rezultat.Errors.Select(e => e.Description));
            throw new InvalidOperationException(
                $"Primul administrator nu a putut fi creat: {erori} (verifică {CheieParola}: cel puțin 8 caractere, " +
                "cu majusculă, minusculă, cifră și simbol).");
        }

        return cont;
    }
}
