using GreenLoot.Infrastructure.Identity;

namespace GreenLoot.Application.Tests.Identity;

// Locking an account after too many wrong passwords at login (SEC-03). The counter and the lockout end
// are Identity's two columns, written by IncercariAutentificare under the row lock before the password is
// checked; this helper tells whether an account is still locked and what the user is told. The login
// flow itself needs the database.
public class BlocareContTests
{
    private static ApplicationUser Cont(DateTimeOffset? blocatPanaLa) => new()
    {
        Email = "ana@greenloot.test",
        Nume = "Popescu",
        Prenume = "Ana",
        LockoutEnd = blocatPanaLa
    };

    [Fact]
    public void SetarileImplicite_DupaCinciParoleGresite_BlocareDeZeceMinute()
    {
        Assert.Equal(5, BlocareCont.IncercariImplicite);
        Assert.Equal(10, BlocareCont.MinuteImplicite);
        Assert.Equal("Auth:BlocajIncercari", BlocareCont.CheieIncercari);
        Assert.Equal("Auth:BlocajMinute", BlocareCont.CheieMinute);
    }

    [Fact]
    public void ContulEBlocatDoarCatTimpTermenulDeBlocareEInViitor()
    {
        Assert.False(BlocareCont.EsteBlocat(Cont(null)));
        Assert.False(BlocareCont.EsteBlocat(Cont(DateTimeOffset.UtcNow.AddMinutes(-1))));
        Assert.True(BlocareCont.EsteBlocat(Cont(DateTimeOffset.UtcNow.AddMinutes(9))));
    }

    [Fact]
    public void MesajulDeBlocare_EsteInRomana_SiArataMinuteleRamaseRotunjiteInSus()
    {
        const string sablon = "Contul este blocat temporar, după prea multe încercări eșuate. Reîncearcă în maximum {0} min.";

        Assert.Equal(string.Format(sablon, 10), BlocareCont.MesajBlocat(Cont(DateTimeOffset.UtcNow.AddMinutes(9).AddSeconds(30))));
        Assert.Equal(string.Format(sablon, 1), BlocareCont.MesajBlocat(Cont(DateTimeOffset.UtcNow.AddSeconds(30))));
    }
}
