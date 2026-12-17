using GreenLoot.Infrastructure;
using GreenLoot.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace GreenLoot.Application.Tests.Identity;

// The Romanian Identity error messages (EroriIdentityRo). The codes stay the standard ones, because
// ConturiService separates the errors of an account creation by code:
//   - the codes that start with "Password"                    -> EroriParola
//   - DuplicateEmail / DuplicateUserName                       -> "the e-mail is already used"
//   - the others (InvalidEmail, InvalidUserName)               -> EroriEmail
public class EroriIdentityRoTests
{
    private static readonly EroriIdentityRo Ro = new();
    private static readonly IdentityErrorDescriber Standard = new();

    [Fact]
    public void CodurileRamanCeleStandard_IarMesajeleNuMaiSuntCeleInEngleza()
    {
        (IdentityError Roman, IdentityError Standard)[] erori =
        [
            (Ro.DefaultError(), Standard.DefaultError()),
            (Ro.DuplicateEmail("ana@greenloot.test"), Standard.DuplicateEmail("ana@greenloot.test")),
            (Ro.DuplicateUserName("ana@greenloot.test"), Standard.DuplicateUserName("ana@greenloot.test")),
            (Ro.InvalidEmail("ana"), Standard.InvalidEmail("ana")),
            (Ro.InvalidUserName("ana"), Standard.InvalidUserName("ana")),
            (Ro.PasswordTooShort(8), Standard.PasswordTooShort(8)),
            (Ro.PasswordRequiresDigit(), Standard.PasswordRequiresDigit()),
            (Ro.PasswordRequiresLower(), Standard.PasswordRequiresLower()),
            (Ro.PasswordRequiresUpper(), Standard.PasswordRequiresUpper()),
            (Ro.PasswordRequiresNonAlphanumeric(), Standard.PasswordRequiresNonAlphanumeric()),
            (Ro.PasswordRequiresUniqueChars(3), Standard.PasswordRequiresUniqueChars(3)),
            (Ro.PasswordMismatch(), Standard.PasswordMismatch()),
            (Ro.ConcurrencyFailure(), Standard.ConcurrencyFailure()),
        ];

        foreach (var (roman, standard) in erori)
        {
            Assert.NotEmpty(roman.Code);
            Assert.Equal(standard.Code, roman.Code);                  // the code is the standard one
            Assert.False(string.IsNullOrWhiteSpace(roman.Description));
            Assert.NotEqual(standard.Description, roman.Description); // the message was translated
        }
    }

    [Fact]
    public void CodurileDupaCareConturiServiceDesparteErorile_SuntCeleAsteptate()
    {
        // ConturiService treats the errors whose code starts with Password as password errors and the rest as e-mail errors.
        string[] deParola =
        [
            Ro.PasswordTooShort(8).Code, Ro.PasswordRequiresDigit().Code, Ro.PasswordRequiresLower().Code,
            Ro.PasswordRequiresUpper().Code, Ro.PasswordRequiresNonAlphanumeric().Code,
        ];
        string[] deEmail =
        [
            Ro.DuplicateEmail("ana@greenloot.test").Code, Ro.DuplicateUserName("ana@greenloot.test").Code,
            Ro.InvalidEmail("ana").Code, Ro.InvalidUserName("ana").Code,
        ];

        Assert.All(deParola, cod => Assert.StartsWith("Password", cod, StringComparison.Ordinal));
        Assert.All(deEmail, cod => Assert.False(cod.StartsWith("Password", StringComparison.Ordinal), cod));
        Assert.Equal("DuplicateEmail", Ro.DuplicateEmail("ana@greenloot.test").Code);
        Assert.Equal("DuplicateUserName", Ro.DuplicateUserName("ana@greenloot.test").Code);
    }

    [Fact]
    public void MesajulDespreLungimeaParolei_ContineLungimeaCeruta()
    {
        Assert.Equal("Parola trebuie să aibă cel puțin 8 caractere.", Ro.PasswordTooShort(8).Description);
        Assert.Equal("Parola trebuie să aibă cel puțin 12 caractere.", Ro.PasswordTooShort(12).Description);
        Assert.Equal("Parola trebuie să conțină cel puțin 3 caractere diferite.", Ro.PasswordRequiresUniqueChars(3).Description);
    }

    [Fact]
    public void MesajeleDespreParola_SuntInRomana()
    {
        Assert.Equal("Parola trebuie să conțină cel puțin o cifră.", Ro.PasswordRequiresDigit().Description);
        Assert.Equal("Parola trebuie să conțină cel puțin o literă mică.", Ro.PasswordRequiresLower().Description);
        Assert.Equal("Parola trebuie să conțină cel puțin o literă mare.", Ro.PasswordRequiresUpper().Description);
        Assert.Equal("Parola trebuie să conțină cel puțin un caracter special (ex. !, ?, #).",
            Ro.PasswordRequiresNonAlphanumeric().Description);
        Assert.Equal("Parola curentă nu este corectă.", Ro.PasswordMismatch().Description);
    }

    [Fact]
    public void MesajulDeEmailDejaFolosit_EsteAcelasiPentruAmbeleVariante()
    {
        // the login name is the e-mail (RequireUniqueEmail), so both duplicates mean the same to the user
        const string asteptat = "Există deja un cont cu acest e-mail.";

        Assert.Equal(asteptat, Ro.DuplicateEmail("ana@greenloot.test").Description);
        Assert.Equal(asteptat, Ro.DuplicateUserName("ana@greenloot.test").Description);
    }

    [Fact]
    public void Identity_EsteConfiguratCuRegulileAratateInFormular_SiCuBlocareaContului()
    {
        // Only the service registrations are built here: no DbContext is created and nothing connects.
        using var servicii = new ServiceCollection()
            .AddInfrastructure("Server=127.0.0.1;Port=1;Database=greenloot_nu_se_conecteaza")
            .BuildServiceProvider();

        Assert.IsType<EroriIdentityRo>(servicii.GetRequiredService<IdentityErrorDescriber>());
        var identity = servicii.GetRequiredService<IOptions<IdentityOptions>>().Value;

        // the password rules the registration form shows (client reguli-parola.ts)
        Assert.Equal(8, identity.Password.RequiredLength);
        Assert.True(identity.Password.RequireDigit);
        Assert.True(identity.Password.RequireUppercase);
        Assert.True(identity.Password.RequireLowercase);
        Assert.True(identity.Password.RequireNonAlphanumeric);
        Assert.True(identity.User.RequireUniqueEmail);

        // the lockout after wrong passwords at login (SEC-03): Identity counts and stores the lockout end
        // with the settings from BlocareCont
        Assert.Equal(BlocareCont.IncercariImplicite, identity.Lockout.MaxFailedAccessAttempts);
        Assert.Equal(TimeSpan.FromMinutes(BlocareCont.MinuteImplicite), identity.Lockout.DefaultLockoutTimeSpan);
    }
}
