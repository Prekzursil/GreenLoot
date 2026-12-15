using GreenLoot.Application.Auth;
using GreenLoot.Domain.Enums;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace GreenLoot.Infrastructure.Identity;

// Implementarea IConturiService cu ASP.NET Core Identity (UserManager)
// UserManager folosește același GreenLootDbContext ca restul cererii, deci intră în tranzacția deschisă în AuthService
public class ConturiService : IConturiService
{
    private readonly UserManager<ApplicationUser> _useri;

    public ConturiService(UserManager<ApplicationUser> useri)
    {
        _useri = useri;
    }

    public async Task<ContUtilizator?> VerificaCredentialeleAsync(string email, string parola)
    {
        var user = await _useri.FindByEmailAsync(email);

        // un cont fără parolă (SISTEM) nu trece de CheckPasswordAsync
        if (user is null || !await _useri.CheckPasswordAsync(user, parola))
        {
            return null;
        }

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

    public async Task<IReadOnlyList<Guid>> IduriAdminiActiviAsync(CancellationToken ct = default) =>
        await _useri.Users
            .Where(u => u.Rol == RolUtilizator.ADMIN && u.Status == StatusUtilizator.ACTIV)
            .Select(u => u.Id)
            .ToListAsync(ct);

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
