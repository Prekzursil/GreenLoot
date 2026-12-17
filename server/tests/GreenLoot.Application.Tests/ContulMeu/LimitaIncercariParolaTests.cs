using GreenLoot.Application.ContulMeu;

namespace GreenLoot.Application.Tests.ContulMeu;

// The limit on guessing the current password at PUT /api/cont/parola (SEC-14): at most five attempts with a
// wrong current password in ten minutes, per account. The endpoint itself needs the database; this is the
// counting, which lives in the memory of the process.
public class LimitaIncercariParolaTests
{
    private static readonly TimeSpan Fereastra = TimeSpan.FromMinutes(10);
    private static readonly DateTime Acum = new(2026, 12, 16, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void PrimeleCinciLocuriSeIau_AlSaseleaISeSpuneCandSeElibereaza()
    {
        var limita = new LimitaIncercariParola(5, Fereastra);
        var cont = Guid.NewGuid();

        for (var i = 0; i < 5; i++)
        {
            Assert.Null(limita.Rezerva(cont, Acum.AddSeconds(i)));
        }

        Assert.Equal(Acum.Add(Fereastra), limita.Rezerva(cont, Acum.AddSeconds(10)));
        Assert.Equal(5, limita.Numarate(cont, Acum.AddSeconds(10)));
    }

    [Fact]
    public void DupaFereastraNumaratoareaPornesteDeLaZero()
    {
        var limita = new LimitaIncercariParola(2, Fereastra);
        var cont = Guid.NewGuid();

        Assert.Null(limita.Rezerva(cont, Acum));
        Assert.Null(limita.Rezerva(cont, Acum));
        Assert.Equal(Acum.Add(Fereastra), limita.Rezerva(cont, Acum.Add(Fereastra).AddSeconds(-1)));

        Assert.Null(limita.Rezerva(cont, Acum.Add(Fereastra)));
        Assert.Null(limita.Rezerva(cont, Acum.Add(Fereastra)));
        Assert.Equal(Acum.Add(Fereastra).Add(Fereastra), limita.Rezerva(cont, Acum.Add(Fereastra)));
    }

    [Fact]
    public void LoculEliberatDupaOParolaCorectaAduceNumaratoareaLaZero()
    {
        var limita = new LimitaIncercariParola(5, Fereastra);
        var cont = Guid.NewGuid();

        // six rounds of "a place taken, then released because the current password was right" never reach the limit
        for (var i = 0; i < 6; i++)
        {
            var la = Acum.AddSeconds(i);
            Assert.Null(limita.Rezerva(cont, la));
            Assert.Equal(1, limita.Numarate(cont, la));
            limita.Elibereaza(cont);
            Assert.Equal(0, limita.Numarate(cont, la));
        }
    }

    [Fact]
    public void ConturileSeNumaraSeparat()
    {
        var limita = new LimitaIncercariParola(1, Fereastra);
        var unul = Guid.NewGuid();
        var altul = Guid.NewGuid();

        Assert.Null(limita.Rezerva(unul, Acum));
        Assert.NotNull(limita.Rezerva(unul, Acum));
        Assert.Null(limita.Rezerva(altul, Acum));
        Assert.Equal(1, limita.Numarate(unul, Acum));
        Assert.Equal(1, limita.Numarate(altul, Acum));
        Assert.Equal(0, limita.Numarate(Guid.NewGuid(), Acum));
    }

    [Fact]
    public async Task CererileTrimiseOdataIauLocuriDistincte()
    {
        var limita = new LimitaIncercariParola(5, Fereastra);
        var cont = Guid.NewGuid();

        var rezultate = await Task.WhenAll(
            Enumerable.Range(0, 20).Select(_ => Task.Run(() => limita.Rezerva(cont, Acum))));

        Assert.Equal(5, rezultate.Count(r => r is null));
        Assert.All(rezultate.Where(r => r is not null), r => Assert.Equal(Acum.Add(Fereastra), r));
        Assert.Equal(5, limita.Numarate(cont, Acum));
    }

    [Fact]
    public void IntrarileCuFereastraInchisaSeUitaCandSAuStransMulte_CeleDeschiseRaman()
    {
        var limita = new LimitaIncercariParola(5, Fereastra);
        for (var i = 0; i < 256; i++)
        {
            Assert.Null(limita.Rezerva(Guid.NewGuid(), Acum));
        }

        var viu = Guid.NewGuid();
        var maiTarziu = Acum.Add(Fereastra).AddMinutes(1);
        Assert.Null(limita.Rezerva(viu, maiTarziu));

        Assert.Equal(1, limita.Intrari);
        Assert.Equal(1, limita.Numarate(viu, maiTarziu));
    }
}
