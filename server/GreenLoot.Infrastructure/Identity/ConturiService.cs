using GreenLoot.Application.Auth;
using GreenLoot.Domain.Enums;
using GreenLoot.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace GreenLoot.Infrastructure.Identity;

// Implementarea IConturiService cu ASP.NET Core Identity (UserManager)
// UserManager folosește același GreenLootDbContext ca restul cererii, deci intră în tranzacția deschisă în AuthService
public class ConturiService : IConturiService
{
    private readonly UserManager<ApplicationUser> _useri;

    // tot contextul cererii, cel al UserManager-ului: de pe el se blochează rândul unui cont pentru administrare
    private readonly GreenLootDbContext _db;
    private readonly IncercariAutentificare _incercari;
    private readonly ILogger<ConturiService> _log;

    // parola și contul folosite când e-mailul nu există: verificarea pe hashul acestei parole
    // costă la fel ca verificarea unei parole greșite pe un cont adevărat
    private const string ParolaFictiva = "GreenLoot-parola-fictiva-nu-se-foloseste!";

    private static readonly ApplicationUser UtilizatorFictiv = new();

    // hashul parolei false, calculat o singură dată pe proces (serviciul se creează la fiecare cerere),
    // cu PasswordHasher-ul aplicației, ca la parolele reale (aceleași setări, deci același cost)
    private static string? _hashFictiv;

    public ConturiService(UserManager<ApplicationUser> useri, GreenLootDbContext db, IncercariAutentificare incercari,
        ILogger<ConturiService> log)
    {
        _useri = useri;
        _db = db;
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

        return await CreeazaAsync(user, parola);
    }

    // administratorul creează alt administrator (raport, W15): contul nu s-a înregistrat singur, deci nu are
    // consimțământ, iar e-mailul i se consideră confirmat. Unicitatea e-mailului e precondiția operației și o
    // verifică Identity la creare (EmailFolosit)
    public async Task<RezultatCreareCont> CreeazaAdministratorAsync(
        string nume, string prenume, string email, int orasId, string parola)
    {
        var user = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            UserName = email,
            Email = email,
            EmailConfirmed = true,
            Nume = nume,
            Prenume = prenume,
            Rol = RolUtilizator.ADMIN,
            OrasId = orasId,
            ConsimtamantLa = null
        };

        var creare = await CreeazaAsync(user, parola);

        if (creare.Cont is null)
        {
            return creare;
        }

        // parola e generată, deci cunoscută de administrator: ștampa contului marchează „parola trebuie
        // schimbată” (StampaCont). Identity scrie la creare o ștampă nouă, care ar înlocui orice valoare pusă
        // înainte, deci marcajul se scrie după creare, în aceeași tranzacție cu jurnalul operației
        user.SecurityStamp = StampaCont.CuParolaDeSchimbat();
        var marcare = await _useri.UpdateAsync(user);

        if (!marcare.Succeeded)
        {
            // descrierile erorilor Identity nu conțin parola
            throw new InvalidOperationException(
                $"Contul de administrator {email} nu a putut fi marcat cu parola de schimbat: " +
                string.Join("; ", marcare.Errors.Select(e => e.Description)));
        }

        // contul din rezultat are ștampa de acum, nu cea scrisă de Identity la creare
        return creare with { Cont = CaCont(user) };
    }

    // creează contul cu parola lui prin Identity (o singură scriere) și desparte erorile Identity
    private async Task<RezultatCreareCont> CreeazaAsync(ApplicationUser user, string parola)
    {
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

    // ChangePasswordAsync scrie o ștampă nouă, nemarcată: o poartă și contul din rezultat, deci tokenul emis
    // cu el e primit, iar cele emise înainte de schimbare nu mai sunt
    public async Task<RezultatSchimbareParola> SchimbaParolaAsync(Guid id, string parolaCurenta, string parolaNoua)
    {
        var user = await _useri.FindByIdAsync(id.ToString());
        if (user is null)
        {
            return new RezultatSchimbareParola(new RezultatModificareCont(EroareModificareCont.ContInexistent, []), null);
        }

        var rezultat = await _useri.ChangePasswordAsync(user, parolaCurenta, parolaNoua);

        return rezultat.Succeeded
            ? new RezultatSchimbareParola(null, CaCont(user))
            : new RezultatSchimbareParola(CaRezultat(rezultat), null);
    }

    // lista administratorului: fără contul SISTEM, ordonată după e-mail, cu căutarea și filtrele din cerere
    // (InterogareConturi)
    public async Task<PaginaConturi> CautaAsync(FiltruConturi filtru, CancellationToken ct = default)
    {
        var conturi = _useri.Users.AsNoTracking().FiltratePrin(filtru);

        var total = await conturi.CountAsync(ct);
        var elemente = await conturi.PaginaDeListat(filtru).ToListAsync(ct);

        return new PaginaConturi(elemente, total);
    }

    // rândul contului rămâne blocat până la commit, ca două decizii simultane asupra lui să nu treacă amândouă;
    // entitatea rămâne în context, deci scrierea de după o găsește fără un drum în plus până la baza de date
    public async Task<ContAdmin?> BlocheazaContAsync(Guid id, CancellationToken ct = default) =>
        (await _db.Users
            .FromSql($"SELECT * FROM utilizator WHERE id = {id} FOR UPDATE")
            .ToListAsync(ct))
        .Select(CaContAdmin)
        .SingleOrDefault();

    public async Task<bool> ExistaEmailAsync(string email, CancellationToken ct = default) =>
        await _useri.FindByEmailAsync(email) is not null;

    public async Task<RezultatModificareCont> SuspendaAsync(Guid id)
    {
        var (user, refuz) = await ContPentruOperatieAsync(id,
            u => u.Rol != RolUtilizator.SISTEM && u.Status == StatusUtilizator.ACTIV);
        if (refuz is not null)
        {
            return refuz;
        }

        user!.Status = StatusUtilizator.SUSPENDAT;
        return CaRezultat(await _useri.UpdateAsync(user));
    }

    public async Task<RezultatModificareCont> ReactivazaAsync(Guid id)
    {
        var (user, refuz) = await ContPentruOperatieAsync(id, u => u.Status == StatusUtilizator.SUSPENDAT);
        if (refuz is not null)
        {
            return refuz;
        }

        user!.Status = StatusUtilizator.ACTIV;
        return CaRezultat(await _useri.UpdateAsync(user));
    }

    public async Task<RezultatModificareCont> DeblocheazaAsync(Guid id)
    {
        var (user, refuz) = await ContPentruOperatieAsync(id, BlocareCont.EsteBlocat);
        if (refuz is not null)
        {
            return refuz;
        }

        user!.AccessFailedCount = 0;
        user.LockoutEnd = null;
        return CaRezultat(await _useri.UpdateAsync(user));
    }

    public async Task<RezultatModificareCont> SeteazaParolaAsync(Guid id, string parola)
    {
        // SISTEM nu are parolă și nu trebuie să capete una
        var (user, refuz) = await ContPentruOperatieAsync(id, u => u.Rol != RolUtilizator.SISTEM);
        if (refuz is not null)
        {
            return refuz;
        }

        // parola trece întâi prin validatorii de parolă ai Identity-ului, ca orice parolă nouă (descrierile
        // erorilor nu o conțin); acesta e și drumul lui UserManager.UpdatePasswordHash, fără pașii lui în plus
        var eroriParola = new List<IdentityError>();
        foreach (var validator in _useri.PasswordValidators)
        {
            eroriParola.AddRange((await validator.ValidateAsync(_useri, user!, parola)).Errors);
        }

        if (eroriParola.Count > 0)
        {
            return new RezultatModificareCont(EroareModificareCont.ParolaInvalida,
                eroriParola.Select(e => e.Description).ToList());
        }

        user!.PasswordHash = _useri.PasswordHasher.HashPassword(user, parola);

        // parola e cunoscută de administrator, deci ștampa nouă a contului marchează „parola trebuie schimbată”
        // (StampaCont). Ea e și o altă ștampă: tokenurile de dinainte de resetare nu mai sunt primite
        user.SecurityStamp = StampaCont.CuParolaDeSchimbat();

        // parola dată de administrator scoate și blocarea contului: parolele greșite de dinainte nu mai contează
        user.AccessFailedCount = 0;
        user.LockoutEnd = null;
        return CaRezultat(await _useri.UpdateAsync(user));
    }

    // contul unei operații de administrator, cu precondiția ei verificată pe rândul din context: lipsește
    // (ContInexistent), precondiția nu mai e îndeplinită (Conflict: altă cerere a schimbat starea între
    // verificarea din serviciu și scriere) sau se poate scrie în el
    private async Task<(ApplicationUser? Cont, RezultatModificareCont? Refuz)> ContPentruOperatieAsync(
        Guid id, Func<ApplicationUser, bool> preconditie)
    {
        var user = await _useri.FindByIdAsync(id.ToString());
        if (user is null)
        {
            return (null, new RezultatModificareCont(EroareModificareCont.ContInexistent, []));
        }

        return preconditie(user) ? (user, null) : (null, Conflict());
    }

    private static RezultatModificareCont Conflict() => new(EroareModificareCont.Conflict, []);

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

    // cu ștampa contului: tokenul emis cu contul acesta (la autentificare și la înregistrare) o poartă (StampaCont)
    private static ContUtilizator CaCont(ApplicationUser user) =>
        new(user.Id, user.Email ?? "", user.Nume, user.Prenume, user.Rol, user.Status, user.SecurityStamp);

    private static ContAdmin CaContAdmin(ApplicationUser user) =>
        new(user.Id, user.Email ?? "", user.Nume, user.Prenume, user.Rol, user.Status, user.CreatLa,
            user.LockoutEnd, user.PasswordHash != null);
}
