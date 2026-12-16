using GreenLoot.Application.Auth;
using GreenLoot.Domain.Enums;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace GreenLoot.Infrastructure.Identity;

// Implementarea IConturiService cu ASP.NET Core Identity (UserManager)
// UserManager folosește același GreenLootDbContext ca restul cererii, deci intră în tranzacția deschisă în AuthService
public class ConturiService : IConturiService
{
    private readonly UserManager<ApplicationUser> _useri;
    private readonly IncercariAutentificare _incercari;
    private readonly ILogger<ConturiService> _log;

    // parola și contul folosite când e-mailul nu există: verificarea pe hashul acestei parole
    // costă la fel ca verificarea unei parole greșite pe un cont adevărat
    private const string ParolaFictiva = "GreenLoot-parola-fictiva-nu-se-foloseste!";

    private static readonly ApplicationUser UtilizatorFictiv = new();

    // hashul parolei false, calculat o singură dată pe proces (serviciul se creează la fiecare cerere),
    // cu PasswordHasher-ul aplicației, ca la parolele reale (aceleași setări, deci același cost)
    private static string? _hashFictiv;

    public ConturiService(UserManager<ApplicationUser> useri, IncercariAutentificare incercari,
        ILogger<ConturiService> log)
    {
        _useri = useri;
        _incercari = incercari;
        _log = log;
    }

    public async Task<ContUtilizator?> VerificaCredentialeleAsync(string email, string parola)
    {
        parola ??= string.Empty;
        var user = await _useri.FindByEmailAsync(email);

        // cont inexistent: parola se verifică și aici pe un hash, ca timpul de răspuns să fie
        // același ca pentru o parolă greșită (altfel s-ar putea afla ce e-mailuri sunt înregistrate)
        if (user is null)
        {
            _hashFictiv ??= _useri.PasswordHasher.HashPassword(UtilizatorFictiv, ParolaFictiva);
            _useri.PasswordHasher.VerifyHashedPassword(UtilizatorFictiv, _hashFictiv, parola);
            return null;
        }

        // un cont fără parolă (SISTEM) nu trece de CheckPasswordAsync; un cont STERS se tratează
        // ca inexistent, deci nu i se schimbă nici numărătoarea de încercări
        if (user.Rol == RolUtilizator.SISTEM || user.Status == StatusUtilizator.STERS)
        {
            await _useri.CheckPasswordAsync(user, parola);
            return null;
        }

        // încercarea se numără înainte de verificarea parolei (vezi IncercariAutentificare): cererile
        // trimise odată pentru același cont trec pe rând, iar cele de peste limită sunt refuzate aici
        // fără să mai verifice vreo parolă. Mesaj propriu, pentru că știm deja că există contul.
        var rezervare = await _incercari.RezervaAsync(user.Id);
        if (!rezervare.Acceptata)
        {
            throw new ContBlocatException(BlocareCont.MesajBlocat(rezervare.BlocataPanaLa));
        }

        if (!await _useri.CheckPasswordAsync(user, parola))
        {
            // fără parolă și fără e-mail în jurnal: doar contul și al câtelea eșec la rând
            if (rezervare.ABlocat)
            {
                _log.LogWarning("Cont blocat după {Numar} parole greșite la rând: contul {IdCont}.",
                    rezervare.Numar, user.Id);
            }
            else
            {
                _log.LogWarning("Autentificare cu parola greșită (a {Numar} încercare la rând): contul {IdCont}.",
                    rezervare.Numar, user.Id);
            }

            return null;
        }

        // la o autentificare reușită numărătoarea încercărilor eșuate se resetează (rezervarea de mai
        // sus a crescut-o; un cont a cărui a N-a parolă e corectă se deblochează tot aici)
        await _incercari.ReusitAsync(user.Id);

        return CaCont(user);
    }

    public async Task<RezultatCreareCont> CreeazaContAsync(ContNou date, string parola)
    {
        var user = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            UserName = date.Email,
            Email = date.Email,
            Nume = date.Nume,
            Prenume = date.Prenume,
            Rol = date.Rol,
            OrasId = date.OrasId,
            ConsimtamantLa = date.ConsimtamantLa
        };

        var rezultat = await _useri.CreateAsync(user, parola);

        if (rezultat.Succeeded)
        {
            return new RezultatCreareCont(CaCont(user), EmailFolosit: false, [], []);
        }

        var erori = rezultat.Errors.ToList();

        // UserName = Email, deci un email folosit poate apărea ca oricare dintre cele două erori
        var emailFolosit = erori.Any(e =>
            e.Code is nameof(IdentityErrorDescriber.DuplicateEmail) or nameof(IdentityErrorDescriber.DuplicateUserName));

        // erorile de parolă au codurile Password*; restul (InvalidEmail, InvalidUserName) țin de email
        var eroriParola = erori
            .Where(e => e.Code.StartsWith("Password", StringComparison.Ordinal))
            .Select(e => e.Description)
            .ToList();
        var eroriEmail = erori
            .Where(e => !e.Code.StartsWith("Password", StringComparison.Ordinal))
            .Select(e => e.Description)
            .ToList();

        return new RezultatCreareCont(null, emailFolosit, eroriParola, eroriEmail);
    }

    public async Task<Guid> IdContSistemAsync(CancellationToken ct = default)
    {
        var id = await _useri.Users
            .Where(u => u.Rol == RolUtilizator.SISTEM)
            .Select(u => (Guid?)u.Id)
            .FirstOrDefaultAsync(ct);

        return id ?? throw new InvalidOperationException("Lipsește contul SISTEM (rolul SISTEM în tabela utilizator)");
    }

    public async Task<IReadOnlyDictionary<Guid, DateCont>> DateConturiAsync(
        IReadOnlyCollection<Guid> iduri, CancellationToken ct = default)
    {
        if (iduri.Count == 0)
        {
            return new Dictionary<Guid, DateCont>();
        }

        var lista = iduri.Distinct().ToArray();
        // EF.Constant generează un IN (...) simplu, sigur pentru cheile Guid salvate ca text
        return await _useri.Users
            .AsNoTracking()
            .Where(u => EF.Constant(lista).Contains(u.Id))
            .Select(u => new DateCont(u.Id, u.Email ?? "", u.Nume, u.Prenume, u.OrasId, u.Status, u.CreatLa))
            .ToDictionaryAsync(c => c.Id, ct);
    }

    public async Task<ProfilCont?> ProfilContAsync(Guid id, CancellationToken ct = default) =>
        await _useri.Users
            .AsNoTracking()
            .Where(u => u.Id == id)
            .Select(u => new ProfilCont(u.Id, u.Email ?? "", u.Nume, u.Prenume, u.Rol, u.Status,
                u.OrasId, u.ConsimtamantLa, u.CreatLa))
            .FirstOrDefaultAsync(ct);

    public async Task<RezultatModificareCont> ModificaDateleAsync(Guid id, string nume, string prenume, int orasId)
    {
        var user = await _useri.FindByIdAsync(id.ToString());
        if (user is null)
        {
            return new RezultatModificareCont(EroareModificareCont.ContInexistent, []);
        }

        user.Nume = nume;
        user.Prenume = prenume;
        user.OrasId = orasId;
        return CaRezultat(await _useri.UpdateAsync(user));
    }

    public async Task<RezultatModificareCont> SchimbaParolaAsync(Guid id, string parolaCurenta, string parolaNoua)
    {
        var user = await _useri.FindByIdAsync(id.ToString());
        if (user is null)
        {
            return new RezultatModificareCont(EroareModificareCont.ContInexistent, []);
        }

        return CaRezultat(await _useri.ChangePasswordAsync(user, parolaCurenta, parolaNoua));
    }

    private static RezultatModificareCont CaRezultat(IdentityResult rezultat)
    {
        if (rezultat.Succeeded)
        {
            return new RezultatModificareCont(null, []);
        }

        var erori = rezultat.Errors.ToList();
        bool Are(string cod) => erori.Any(e => e.Code == cod);
        static bool DeParola(IdentityError e) => e.Code.StartsWith("Password", StringComparison.Ordinal);

        // PasswordMismatch începe tot cu Password, deci se verifică înaintea regulilor de parolă
        var tip = Are(nameof(IdentityErrorDescriber.PasswordMismatch)) ? EroareModificareCont.ParolaCurentaGresita
            : Are(nameof(IdentityErrorDescriber.ConcurrencyFailure)) ? EroareModificareCont.Conflict
            : erori.Any(DeParola) ? EroareModificareCont.ParolaInvalida
            : EroareModificareCont.Altele;

        var mesaje = erori
            .Where(e => tip != EroareModificareCont.ParolaInvalida || DeParola(e))
            .Select(e => e.Description)
            .ToList();

        return new RezultatModificareCont(tip, mesaje);
    }

    private static ContUtilizator CaCont(ApplicationUser user) =>
        new(user.Id, user.Email ?? "", user.Nume, user.Prenume, user.Rol, user.Status);
}
