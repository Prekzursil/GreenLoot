using GreenLoot.Application.Auth;
using GreenLoot.Domain.Enums;
using GreenLoot.Infrastructure.Identity;
using Microsoft.Extensions.Caching.Memory;

namespace GreenLoot.Application.Tests.Identity;

// The cache of the account states (StareContCache) with a real in-memory cache and a read of the database that
// the test holds in its hand, so that a read can be kept in flight across a write. It also holds the state that
// ContulMeuService writes after a change of the password (StareCont.Din). What cannot come here: the 30 seconds
// of an entry (the in-memory cache keeps its own clock), the read of the account through UserManager, and the
// call that ContulMeuService makes after the change.
public class StareContCacheTests : IDisposable
{
    private const string StampaDeDinainte = "stamp-of-before";
    private const string StampaDeDupa = "stamp-of-after";

    private static readonly Guid Id = Guid.NewGuid();
    private static readonly StareCont Inainte = new(RolUtilizator.VOLUNTAR, StatusUtilizator.ACTIV, StampaDeDinainte);
    private static readonly StareCont Dupa = new(RolUtilizator.VOLUNTAR, StatusUtilizator.ACTIV, StampaDeDupa);

    private readonly MemoryCache cache = new(new MemoryCacheOptions());

    // how many times the database was asked, and what it answers
    private int citiri;
    private Func<Task<StareCont?>> baza = () => Task.FromResult<StareCont?>(Inainte);

    // ---------- what is read and what is kept ----------

    [Fact]
    public async Task FaraIntrare_SeCitesteDinBaza_ODataApoiSeTineInCache()
    {
        var stari = new StareContCache(cache, TimeSpan.FromSeconds(30));

        Assert.Equal(Inainte, await stari.ActualaAsync(Id, CitesteAsync));
        baza = () => Task.FromResult<StareCont?>(Dupa);            // the database moves on, the entry stays
        Assert.Equal(Inainte, await stari.ActualaAsync(Id, CitesteAsync));
        Assert.Equal(1, citiri);
    }

    [Fact]
    public async Task StareaScrisa_SeDaMaiDeparte_FaraSaSeMaiCiteascaBaza()
    {
        var stari = new StareContCache(cache, TimeSpan.FromSeconds(30));
        await stari.ActualaAsync(Id, CitesteAsync);                // the entry of before the change, as in a live process

        stari.Scrie(Id, Dupa);

        Assert.Equal(Dupa, await stari.ActualaAsync(Id, CitesteAsync));
        Assert.Equal(1, citiri);
    }

    [Fact]
    public async Task ContStersDinCache_SeCitesteIarLaUrmatoareaCerere()
    {
        var stari = new StareContCache(cache, TimeSpan.FromSeconds(30));
        await stari.ActualaAsync(Id, CitesteAsync);
        baza = () => Task.FromResult<StareCont?>(Dupa);

        stari.Sterge(Id);

        Assert.Equal(Dupa, await stari.ActualaAsync(Id, CitesteAsync));
        Assert.Equal(2, citiri);
    }

    [Fact]
    public async Task ContCareNuMaiExista_RamaneInCacheCaAtare()
    {
        var stari = new StareContCache(cache, TimeSpan.FromSeconds(30));
        baza = () => Task.FromResult<StareCont?>(null);

        Assert.Null(await stari.ActualaAsync(Id, CitesteAsync));
        Assert.Null(await stari.ActualaAsync(Id, CitesteAsync));
        Assert.Equal(1, citiri);
    }

    // ---------- a read in flight across a change (the case of a request of the account that began
    // before the commit of the change and ended after it) ----------

    [Fact]
    public async Task CitirePornitaInainteDeScriere_SiTerminataDupa_NuPuneStareaVecheInapoi()
    {
        var stari = new StareContCache(cache, TimeSpan.FromSeconds(30));
        var poarta = new TaskCompletionSource<StareCont?>(TaskCreationOptions.RunContinuationsAsynchronously);
        baza = () => poarta.Task;                                 // the database takes its time
        var citire = stari.ActualaAsync(Id, CitesteAsync);        // a request of the account began before the change
        Assert.Equal(1, citiri);

        stari.Scrie(Id, Dupa);                                    // the password was changed: the new state is written
        poarta.SetResult(Inainte);                                // the read of before ends with what it found

        Assert.Equal(Inainte, await citire);                      // its own caller gets what it read
        Assert.Equal(Dupa, await stari.ActualaAsync(Id, CitesteAsync));   // the next one gets the state of the answer
        Assert.Equal(1, citiri);                                  // and the database was not asked again for it
    }

    [Fact]
    public async Task CitirePornitaInainteDeStergere_SiTerminataDupa_NuRamaneInCache()
    {
        var stari = new StareContCache(cache, TimeSpan.FromSeconds(30));
        var poarta = new TaskCompletionSource<StareCont?>(TaskCreationOptions.RunContinuationsAsynchronously);
        baza = () => poarta.Task;
        var citire = stari.ActualaAsync(Id, CitesteAsync);

        stari.Sterge(Id);                                         // an administrator suspended the account, say
        poarta.SetResult(Inainte);

        Assert.Equal(Inainte, await citire);
        baza = () => Task.FromResult<StareCont?>(Dupa);
        Assert.Equal(Dupa, await stari.ActualaAsync(Id, CitesteAsync));   // read again, not the state of before
        Assert.Equal(2, citiri);
    }

    [Fact]
    public async Task ScriereaUnuiCont_NuIncalcesteCitireaUnuiAltCont()
    {
        var stari = new StareContCache(cache, TimeSpan.FromSeconds(30));
        var altId = Guid.NewGuid();
        var poarta = new TaskCompletionSource<StareCont?>(TaskCreationOptions.RunContinuationsAsynchronously);
        baza = () => poarta.Task;
        var citire = stari.ActualaAsync(altId, CitesteAsync);

        stari.Scrie(Id, Dupa);                                    // another account changed meanwhile
        poarta.SetResult(Inainte);

        Assert.Equal(Inainte, await citire);
        Assert.Equal(Inainte, await stari.ActualaAsync(altId, CitesteAsync));   // kept: that account was not touched
        Assert.Equal(1, citiri);
    }

    // ---------- the state written after a change of the password ----------

    [Fact]
    public void StareaDupaSchimbare_SeFaceDinContulDeDupaSchimbare_CuRolulStareaSiStampaLui()
    {
        var cont = new ContUtilizator(Id, "ana@greenloot.test", "Ana", "Ionescu", RolUtilizator.COORDONATOR,
            StatusUtilizator.ACTIV, StampaDeDupa);

        var stare = StareCont.Din(cont);

        Assert.Equal(RolUtilizator.COORDONATOR, stare.Rol);
        Assert.Equal(StatusUtilizator.ACTIV, stare.Status);
        Assert.Equal(StampaDeDupa, stare.Stampa);
    }

    private Task<StareCont?> CitesteAsync(Guid id, CancellationToken ct)
    {
        citiri++;
        return baza();
    }

    public void Dispose() => cache.Dispose();
}
