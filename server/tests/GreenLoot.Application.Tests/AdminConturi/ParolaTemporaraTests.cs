using GreenLoot.Application.AdminConturi;
using GreenLoot.Infrastructure;
using GreenLoot.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using System.Text.RegularExpressions;

namespace GreenLoot.Application.Tests.AdminConturi;

// The temporary password an administrator hands to an account (password reset, new administrator): 20
// characters from an alphabet without the signs that are confused when read (0 O 1 l I), in four groups of five
// joined by "-", with an upper-case letter, a lower-case letter and a digit. The last test checks the values
// against the password rules the API is configured with (AddInfrastructure).
public class ParolaTemporaraTests
{
    private const string Confuze = "0O1lI";

    private static readonly Regex Forma = new($"^[{ParolaTemporara.Alfabet}]{{5}}(-[{ParolaTemporara.Alfabet}]{{5}}){{3}}$");

    // ---------- the alphabet ----------

    [Fact]
    public void Alfabetul_Are57DeSemneDistincte_FaraCeleCareSeConfunda_CuToateCeleTreiFeluri()
    {
        Assert.Equal(57, ParolaTemporara.Alfabet.Length);
        Assert.Equal(ParolaTemporara.Alfabet.Length, ParolaTemporara.Alfabet.Distinct().Count());
        Assert.DoesNotContain(ParolaTemporara.Alfabet, c => Confuze.Contains(c));
        Assert.Contains(ParolaTemporara.Alfabet, char.IsUpper);
        Assert.Contains(ParolaTemporara.Alfabet, char.IsLower);
        Assert.Contains(ParolaTemporara.Alfabet, char.IsDigit);
        Assert.DoesNotContain(ParolaTemporara.Alfabet, char.IsControl);
    }

    // ---------- the shape ----------

    [Fact]
    public void Forma_PatruGrupeDeCinciSemneDespartitePrinCratima()
    {
        var parola = ParolaTemporara.Genereaza();
        var grupe = parola.Split(ParolaTemporara.Despartitor);

        Assert.Equal(ParolaTemporara.Grupe, grupe.Length);
        Assert.All(grupe, grup => Assert.Equal(ParolaTemporara.CaracterePerGrupa, grup.Length));
        Assert.Equal(23, parola.Length);                                   // 20 signs and 3 separators
        Assert.All(parola, semn => Assert.True(semn == ParolaTemporara.Despartitor || ParolaTemporara.Alfabet.Contains(semn)));
        Assert.Equal(20, parola.Count(char.IsLetterOrDigit));
    }

    [Fact]
    public void FiecareValoare_AreLiteraMicaLiteraMareSiCifra_Iar200SuntDiferiteIntreEle()
    {
        var valori = Enumerable.Range(0, 200).Select(_ => ParolaTemporara.Genereaza()).ToArray();

        // as many different values as there are values: every pair is different
        Assert.Equal(valori.Length, valori.Distinct().Count());

        foreach (var parola in valori)
        {
            Assert.Matches(Forma, parola);
            Assert.Contains(parola, char.IsUpper);
            Assert.Contains(parola, char.IsLower);
            Assert.Contains(parola, char.IsDigit);
            Assert.DoesNotContain(parola, c => Confuze.Contains(c));
        }
    }

    // ---------- the password rules of the API ----------

    [Fact]
    public async Task ParolaTreceValidatorulDeParolaAlIdentityului_CuRegulileCuCareEConfiguratApiul()
    {
        // only the service registrations of the API are built: no DbContext is created and nothing connects
        using var servicii = new ServiceCollection()
            .AddInfrastructure("Server=127.0.0.1;Port=1;Database=greenloot_nu_se_conecteaza")
            .BuildServiceProvider();

        // the validator reads the rules from the options of the manager (minimum length, digit, upper, lower,
        // special character); the manager itself stands on a store that keeps nothing
        var manager = new UserManager<ApplicationUser>(
            new MagazinGol(),
            servicii.GetRequiredService<IOptions<IdentityOptions>>(),
            new PasswordHasher<ApplicationUser>(),
            [],
            [],
            new UpperInvariantLookupNormalizer(),
            servicii.GetRequiredService<IdentityErrorDescriber>(),
            servicii,
            NullLogger<UserManager<ApplicationUser>>.Instance);
        var validator = new PasswordValidator<ApplicationUser>();
        var cont = new ApplicationUser { Email = "admin.nou@greenloot.test", UserName = "admin.nou@greenloot.test" };

        for (var i = 0; i < 200; i++)
        {
            var rezultat = await validator.ValidateAsync(manager, cont, ParolaTemporara.Genereaza());
            Assert.True(rezultat.Succeeded, string.Join("; ", rezultat.Errors.Select(e => e.Description)));
        }

        // the same rules do refuse a value of the same length without the special character (the separators),
        // so the check above is not a trivial one
        var respins = await validator.ValidateAsync(manager, cont, "Abcde2Abcde2Abcde2Abcde");
        Assert.False(respins.Succeeded);
        Assert.Contains(respins.Errors, e => e.Code == nameof(IdentityErrorDescriber.PasswordRequiresNonAlphanumeric));
    }

    // a user store that keeps nothing: validating a password touches only the options of the manager
    private sealed class MagazinGol : IUserStore<ApplicationUser>
    {
        public Task<IdentityResult> CreateAsync(ApplicationUser user, CancellationToken cancellationToken) =>
            Task.FromResult(IdentityResult.Success);

        public Task<IdentityResult> DeleteAsync(ApplicationUser user, CancellationToken cancellationToken) =>
            Task.FromResult(IdentityResult.Success);

        public Task<ApplicationUser?> FindByIdAsync(string userId, CancellationToken cancellationToken) =>
            Task.FromResult<ApplicationUser?>(null);

        public Task<ApplicationUser?> FindByNameAsync(string normalizedUserName, CancellationToken cancellationToken) =>
            Task.FromResult<ApplicationUser?>(null);

        public Task<string?> GetNormalizedUserNameAsync(ApplicationUser user, CancellationToken cancellationToken) =>
            Task.FromResult<string?>(null);

        public Task<string> GetUserIdAsync(ApplicationUser user, CancellationToken cancellationToken) =>
            Task.FromResult(user.Id.ToString());

        public Task<string?> GetUserNameAsync(ApplicationUser user, CancellationToken cancellationToken) =>
            Task.FromResult<string?>(user.UserName);

        public Task SetNormalizedUserNameAsync(ApplicationUser user, string? normalizedName, CancellationToken cancellationToken) =>
            Task.CompletedTask;

        public Task SetUserNameAsync(ApplicationUser user, string? userName, CancellationToken cancellationToken)
        {
            user.UserName = userName;
            return Task.CompletedTask;
        }

        public Task<IdentityResult> UpdateAsync(ApplicationUser user, CancellationToken cancellationToken) =>
            Task.FromResult(IdentityResult.Success);

        public void Dispose()
        {
        }
    }
}
