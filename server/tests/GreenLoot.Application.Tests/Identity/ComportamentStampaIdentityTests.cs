using GreenLoot.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace GreenLoot.Application.Tests.Identity;

// What ASP.NET Core Identity does with the security stamp of an account: the UserManager of the shared
// framework on a store that keeps the users in memory (no database, no network). The server relies on these
// facts (ConturiService, StareContMiddleware): a password change writes a new stamp, so the tokens issued
// before it are refused and the mark "the password must be changed" lifts by itself; creating an account
// writes a new stamp over any value the account had before, so that mark is written after the creation; a
// plain update keeps the stamp.
public class ComportamentStampaIdentityTests
{
    private const string Parola = "O-parola-puternica-1!";
    private const string ParolaNoua = "Alta-parola-puternica-2!";
    private const string StampaMarcata = "reset:stampă-dată-înainte-de-schimbare";

    private static (UserManager<ApplicationUser> Manager, ApplicationUser Cont) ContCuParola()
    {
        var manager = new UserManager<ApplicationUser>(new MagazinInMemorie(), Options.Create(new IdentityOptions()),
            new PasswordHasher<ApplicationUser>(), [], [], new UpperInvariantLookupNormalizer(),
            new IdentityErrorDescriber(), new ServiceCollection().BuildServiceProvider(),
            NullLogger<UserManager<ApplicationUser>>.Instance);
        var cont = new ApplicationUser { UserName = "ana@greenloot.test", Email = "ana@greenloot.test", Rol = Domain.Enums.RolUtilizator.VOLUNTAR };

        return (manager, cont);
    }

    private static async Task<string> StampaAsync(UserManager<ApplicationUser> manager, ApplicationUser cont) =>
        await manager.GetSecurityStampAsync(cont) ?? "";

    [Fact]
    public async Task CreareaContului_ScrieOStampaNoua_ChiarDacaContulAreUnaInainte()
    {
        var (manager, cont) = ContCuParola();
        cont.SecurityStamp = StampaMarcata;

        Assert.True((await manager.CreateAsync(cont, Parola)).Succeeded);

        var stampa = await StampaAsync(manager, cont);
        Assert.NotEqual(StampaMarcata, stampa);
        Assert.False(string.IsNullOrEmpty(stampa));
    }

    [Fact]
    public async Task ActualizareaContului_PastreazaStampaScrisaInEa()
    {
        var (manager, cont) = ContCuParola();
        await manager.CreateAsync(cont, Parola);

        cont.SecurityStamp = StampaMarcata;
        Assert.True((await manager.UpdateAsync(cont)).Succeeded);

        Assert.Equal(StampaMarcata, await StampaAsync(manager, cont));
    }

    [Fact]
    public async Task SchimbareaParolei_ScrieOStampaNoua_Nemarcata()
    {
        var (manager, cont) = ContCuParola();
        await manager.CreateAsync(cont, Parola);
        cont.SecurityStamp = StampaMarcata;
        await manager.UpdateAsync(cont);

        Assert.True((await manager.ChangePasswordAsync(cont, Parola, ParolaNoua)).Succeeded);

        var stampa = await StampaAsync(manager, cont);
        Assert.NotEqual(StampaMarcata, stampa);
        Assert.False(string.IsNullOrEmpty(stampa));
        Assert.False(stampa.StartsWith("reset:", StringComparison.Ordinal), stampa);
        Assert.True(await manager.CheckPasswordAsync(cont, ParolaNoua));
    }

    [Fact]
    public async Task ParolaCurentaGresita_NuSchimbaNiciParolaNiciStampa()
    {
        var (manager, cont) = ContCuParola();
        await manager.CreateAsync(cont, Parola);
        var inainte = await StampaAsync(manager, cont);

        var rezultat = await manager.ChangePasswordAsync(cont, "gresita", ParolaNoua);

        Assert.False(rezultat.Succeeded);
        Assert.Contains(rezultat.Errors, e => e.Code == nameof(IdentityErrorDescriber.PasswordMismatch));
        Assert.Equal(inainte, await StampaAsync(manager, cont));
        Assert.False(await manager.CheckPasswordAsync(cont, ParolaNoua));
        Assert.True(await manager.CheckPasswordAsync(cont, Parola));
    }

    // a user store that keeps the users in a list, as the columns of the user table keep them: the name, the
    // password hash and the security stamp; nothing else of Identity is needed on this road
    private sealed class MagazinInMemorie : IUserPasswordStore<ApplicationUser>, IUserSecurityStampStore<ApplicationUser>
    {
        private readonly List<ApplicationUser> _conturi = [];

        public Task<IdentityResult> CreateAsync(ApplicationUser user, CancellationToken cancellationToken)
        {
            _conturi.Add(user);
            return Task.FromResult(IdentityResult.Success);
        }

        public Task<IdentityResult> UpdateAsync(ApplicationUser user, CancellationToken cancellationToken) =>
            Task.FromResult(_conturi.Contains(user) ? IdentityResult.Success : IdentityResult.Failed());

        public Task<IdentityResult> DeleteAsync(ApplicationUser user, CancellationToken cancellationToken)
        {
            _conturi.Remove(user);
            return Task.FromResult(IdentityResult.Success);
        }

        public Task<ApplicationUser?> FindByIdAsync(string userId, CancellationToken cancellationToken) =>
            Task.FromResult(_conturi.FirstOrDefault(u => u.Id.ToString() == userId));

        public Task<ApplicationUser?> FindByNameAsync(string normalizedUserName, CancellationToken cancellationToken) =>
            Task.FromResult(_conturi.FirstOrDefault(u => u.NormalizedUserName == normalizedUserName));

        public Task<string?> GetNormalizedUserNameAsync(ApplicationUser user, CancellationToken cancellationToken) =>
            Task.FromResult(user.NormalizedUserName);

        public Task<string> GetUserIdAsync(ApplicationUser user, CancellationToken cancellationToken) =>
            Task.FromResult(user.Id.ToString());

        public Task<string?> GetUserNameAsync(ApplicationUser user, CancellationToken cancellationToken) =>
            Task.FromResult(user.UserName);

        public Task SetNormalizedUserNameAsync(ApplicationUser user, string? normalizedName, CancellationToken cancellationToken)
        {
            user.NormalizedUserName = normalizedName;
            return Task.CompletedTask;
        }

        public Task SetUserNameAsync(ApplicationUser user, string? userName, CancellationToken cancellationToken)
        {
            user.UserName = userName;
            return Task.CompletedTask;
        }

        public Task<string?> GetPasswordHashAsync(ApplicationUser user, CancellationToken cancellationToken) =>
            Task.FromResult(user.PasswordHash);

        public Task<bool> HasPasswordAsync(ApplicationUser user, CancellationToken cancellationToken) =>
            Task.FromResult(user.PasswordHash is not null);

        public Task SetPasswordHashAsync(ApplicationUser user, string? passwordHash, CancellationToken cancellationToken)
        {
            user.PasswordHash = passwordHash;
            return Task.CompletedTask;
        }

        public Task<string?> GetSecurityStampAsync(ApplicationUser user, CancellationToken cancellationToken) =>
            Task.FromResult(user.SecurityStamp);

        public Task SetSecurityStampAsync(ApplicationUser user, string? stamp, CancellationToken cancellationToken)
        {
            user.SecurityStamp = stamp;
            return Task.CompletedTask;
        }

        public void Dispose()
        {
        }
    }
}
