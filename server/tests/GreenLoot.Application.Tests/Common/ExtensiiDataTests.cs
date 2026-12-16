using GreenLoot.Application.Common;

namespace GreenLoot.Application.Tests.Common;

// LaUtc: MySQL returns date and time columns with Kind = Unspecified; the API must present them as UTC instants.
public class ExtensiiDataTests
{
    private static readonly DateTime Valoare = new(2026, 12, 15, 10, 30, 0); // Kind = Unspecified

    [Fact]
    public void LaUtc_MarcheazaValoareaCaUtc_FaraSaOSchimbe()
    {
        // SpecifyKind, not a conversion: ToUniversalTime would treat a value without Kind as server-local
        // time and shift it, so the stored instant would move on a host that is not set to UTC.
        var rezultat = Valoare.LaUtc();

        Assert.Equal(DateTimeKind.Utc, rezultat.Kind);
        Assert.Equal(Valoare.Ticks, rezultat.Ticks);
        Assert.Equal(new DateTime(2026, 12, 15, 10, 30, 0, DateTimeKind.Utc), rezultat);
    }

    [Fact]
    public void LaUtc_OValoareDejaUtc_RamaneNeschimbata()
    {
        var utc = new DateTime(2026, 12, 15, 10, 30, 0, DateTimeKind.Utc);

        Assert.Equal(utc, utc.LaUtc());
        Assert.Equal(DateTimeKind.Utc, utc.LaUtc().Kind);
    }
}
