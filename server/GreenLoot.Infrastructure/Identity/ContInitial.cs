using GreenLoot.Application.AdminConturi;
using GreenLoot.Application.Common;
using GreenLoot.Domain.Audit;
using GreenLoot.Domain.Enums;
using GreenLoot.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using MySqlConnector;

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

    // parola are și o lungime maximă, ca la înregistrare (InregistrareRequest) și la schimbarea parolei
    public const int LungimeMaximaParola = 128;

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

    // o parolă mai lungă decât se primește la înregistrare se refuză înainte de validatorii Identity-ului, cu un
    // mesaj care numește setarea și nu spune parola; null când lungimea e în regulă
    public static string? EroareLungimeParola(string? parola) =>
        parola is { Length: > LungimeMaximaParola }
            ? $"{CheieParola} poate avea cel mult {LungimeMaximaParola} de caractere."
            : null;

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

        // adresa trebuie să fie bine formatată, ca la un cont nou; parola nu poate fi mai lungă decât la
        // înregistrare și nici cea publicată cândva în README, chiar dacă cineva o setează aici (la fel refuză și
        // datele demo)
        if (ReguliAdminConturi.EroareEmail(email) is { } eroareAdresa)
        {
            throw new InvalidOperationException($"{CheieEmail}: {eroareAdresa}");
        }

        if (EroareLungimeParola(parola) is { } eroareLungime)
        {
            throw new InvalidOperationException(eroareLungime);
        }

        if (DateDemo.EsteAmprentaParoleiPublicata(parola))
        {
            throw new InvalidOperationException(
                $"{CheieParola} este parola demo care a fost publicată în README: alege alta, care respectă politica.");
        }

        // contul și intrarea din jurnal ajung în baza de date împreună sau deloc: aceeași tranzacție. Autorul
        // din jurnal e contul tehnic SISTEM, ca la orice operație pe care nu a făcut-o un om din aplicație. La a
        // doua încercare contextul e curățat (Tranzactii), de aceea contul se construiește abia aici, nu înainte.
        // Două instanțe pornite împreună pe o bază de date goală văd amândouă că adresa lipsește, iar cea care
        // inserează a doua află că numele de utilizator sau e-mailul e deja luat: de la Identity, dacă celălalt
        // cont se vedea deja, altfel de la baza de date. Atunci se hotărăște după tranzacție, printr-o citire
        // nouă: înăuntrul ei baza de date arată cum la începutul ei, deci celălalt administrator s-ar putea să
        // nu se vadă. Dacă adresa aparține unui administrator, nu mai e nimic de făcut (fără jurnal și fără log);
        // orice alt dublu eșuează pornirea ca înainte
        (ApplicationUser? Cont, string? MesajDublu) creare;
        try
        {
            creare = await Tranzactii.CuReincercareAsync(db, async token =>
            {
                var idSistem = await ContTehnic.AsiguraAsync(servicii, token);
                var (cont, mesajDublu) = await CreeazaAdministratorAsync(useri, email, parola);

                if (cont is null)
                {
                    return (cont, mesajDublu);
                }

                // în jurnal e adresa contului, nu parola: metoda nu primește nicio parolă
                JurnalizeazaCrearea(db, idSistem, cont.Id, email);
                await db.SaveChangesAsync(token);
                return (cont, (string?)null);
            }, ct);
        }
        catch (DbUpdateException ex) when (ex.InnerException is MySqlException { Number: 1062 })
        {
            // inserarea refuzată de baza de date pentru o valoare care trebuie să fie unică (MySQL 1062):
            // aceeași hotărâre, tot după ce tranzacția s-a încheiat
            if (await ExistaAdministratorAsync(useri, email))
            {
                return;
            }

            throw;
        }

        if (creare.Cont is null)
        {
            if (await ExistaAdministratorAsync(useri, email))
            {
                return;
            }

            throw new InvalidOperationException(creare.MesajDublu!);
        }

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
    // dacă Identity îl refuză. Un singur refuz nu aruncă: numele de utilizator sau e-mailul e deja al altui cont
    // (întâmplat între verificarea din AsiguraAsync și inserare, de obicei prin cealaltă instanță pornită); atunci
    // îl dă mai departe, cu mesajul cu care ar eșua pornirea
    private static async Task<(ApplicationUser? Cont, string? MesajDublu)> CreeazaAdministratorAsync(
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

        if (rezultat.Succeeded)
        {
            return (cont, null);
        }

        // descrierile erorilor Identity nu conțin parola
        var erori = string.Join("; ", rezultat.Errors.Select(e => e.Description));
        var mesaj = $"Primul administrator nu a putut fi creat: {erori} (verifică {CheieParola}: cel puțin 8 caractere, " +
            "cu majusculă, minusculă, cifră și simbol).";

        // UserName e adresa, deci o adresă luată poate apărea ca oricare dintre cele două erori
        // (ca în ConturiService.CreeazaAsync)
        return rezultat.Errors.Any(e =>
            e.Code is nameof(IdentityErrorDescriber.DuplicateEmail) or nameof(IdentityErrorDescriber.DuplicateUserName))
            ? (null, mesaj)
            : throw new InvalidOperationException(mesaj);
    }

    // adresa dată aparține acum unui administrator (de obicei celui făcut de cealaltă instanță pornită)
    private static async Task<bool> ExistaAdministratorAsync(UserManager<ApplicationUser> useri, string email) =>
        await useri.FindByEmailAsync(email) is { Rol: RolUtilizator.ADMIN };
}
