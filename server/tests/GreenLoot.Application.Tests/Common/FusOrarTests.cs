using GreenLoot.Application.Common;

namespace GreenLoot.Application.Tests.Common;

// The time zone of the application (CR-1.6): the client sends local wall-clock times from Romania without an
// offset, and the server compares and stores instants in UTC. Romania is at UTC+2 in winter and UTC+3 in summer.
public class FusOrarTests
{
    private static readonly FusOrar Romania = FusOrar.Prestabilit;

    private static DateTime Utc(int an, int luna, int zi, int ora, int minut = 0) =>
        new(an, luna, zi, ora, minut, 0, DateTimeKind.Utc);

    // a local wall-clock time without an offset, as the client sends it
    private static DateTime Local(int an, int luna, int zi, int ora, int minut = 0) =>
        new(an, luna, zi, ora, minut, 0); // Kind = Unspecified

    [Fact]
    public void FusulImplicit_EsteEuropeBucharest()
    {
        Assert.Equal("Europe/Bucharest", FusOrar.IdImplicit);
        Assert.Equal("App:FusOrar", FusOrar.SectiuneConfigurare);
        Assert.Equal(FusOrar.IdImplicit, Romania.Id);
        Assert.Equal(FusOrar.IdImplicit, new FusOrar(null).Id);
        Assert.Equal(FusOrar.IdImplicit, new FusOrar("   ").Id);
        Assert.Same(Romania, FusOrar.Prestabilit);
    }

    [Theory]
    [InlineData(1, 10, 9, 10, 7)]   // winter (UTC+2): 09:00 in Bucharest is 07:00 UTC
    [InlineData(7, 15, 9, 15, 6)]   // summer (UTC+3): 09:00 in Bucharest is 06:00 UTC
    [InlineData(1, 10, 0, 9, 22)]   // local midnight is 22:00 UTC of the previous day in winter
    [InlineData(7, 15, 0, 14, 21)]  // ... and 21:00 UTC of the previous day in summer
    public void OraLocalaFaraOffset_EsteCititaInFusulRomaniei(int luna, int zi, int oraLocala, int ziUtc, int oraUtc)
    {
        var utc = Romania.InUtc(Local(2027, luna, zi, oraLocala));

        Assert.Equal(DateTimeKind.Utc, utc.Kind);
        Assert.Equal(Utc(2027, luna, ziUtc, oraUtc), utc);
    }

    [Fact]
    public void UnMomentCareAreDejaUnFus_RamaneAcelasiInstant()
    {
        // an instant in UTC (sent with "Z") is kept as it is
        var utc = Utc(2027, 1, 10, 7);
        Assert.Equal(utc, Romania.InUtc(utc));
        Assert.Equal(DateTimeKind.Utc, Romania.InUtc(utc).Kind);

        // Kind = Local is an instant of the host that runs the server: it is converted with the host's own zone
        var local = new DateTime(2027, 1, 10, 7, 0, 0, DateTimeKind.Local);
        Assert.Equal(local.ToUniversalTime(), Romania.InUtc(local));
    }

    [Theory]
    [InlineData(1, 10, 7, 10, 9)]    // 07:00 UTC is 09:00 in Bucharest in winter
    [InlineData(7, 15, 6, 15, 9)]    // ... and 06:00 UTC is 09:00 in summer
    [InlineData(1, 10, 23, 11, 1)]   // 23:00 UTC is 01:00 the next day
    public void InLocal_ArataOraDinBucurestiLaUnMomentInUtc(int luna, int zi, int oraUtc, int ziLocala, int oraLocala)
    {
        var local = Romania.InLocal(Utc(2027, luna, zi, oraUtc));

        Assert.Equal(Local(2027, luna, ziLocala, oraLocala), local);
    }

    [Fact]
    public void ZiuaDeCalendarDinBucuresti_EsteIntervalulCorectInUtc()
    {
        // The date filter of the action list: the user picks a local day.
        var iarna = Romania.ZiuaInUtc(new DateOnly(2027, 1, 10));

        Assert.Equal(Utc(2027, 1, 9, 22), iarna.DeLa);
        Assert.Equal(Utc(2027, 1, 10, 22), iarna.PanaLa);
        Assert.Equal(TimeSpan.FromHours(24), iarna.PanaLa - iarna.DeLa);

        var vara = Romania.ZiuaInUtc(new DateOnly(2027, 7, 15));

        Assert.Equal(Utc(2027, 7, 14, 21), vara.DeLa);
        Assert.Equal(Utc(2027, 7, 15, 21), vara.PanaLa);
    }

    [Fact]
    public void OActiuneDeLaOraUnuNoaptea_ApartineZileiLocale_NuCeleiAnterioare()
    {
        // CR-1.6: comparing a local day with UTC instants put every action that started before 02:00 / 03:00
        // local time on the previous day.
        var actiune = Romania.InUtc(Local(2027, 1, 10, 1, 0));
        var ziua = Romania.ZiuaInUtc(new DateOnly(2027, 1, 10));

        Assert.Equal(Utc(2027, 1, 9, 23), actiune);
        Assert.InRange(actiune, ziua.DeLa, ziua.PanaLa.AddTicks(-1));
    }

    [Fact]
    public void ZiuaSchimbariiOrei_Are23DeOrePrimavara_Si25Toamna()
    {
        var primavara = Romania.ZiuaInUtc(new DateOnly(2027, 3, 28));
        var toamna = Romania.ZiuaInUtc(new DateOnly(2027, 10, 31));

        Assert.Equal(Utc(2027, 3, 27, 22), primavara.DeLa);
        Assert.Equal(Utc(2027, 3, 28, 21), primavara.PanaLa);
        Assert.Equal(TimeSpan.FromHours(23), primavara.PanaLa - primavara.DeLa);

        Assert.Equal(Utc(2027, 10, 30, 21), toamna.DeLa);
        Assert.Equal(Utc(2027, 10, 31, 22), toamna.PanaLa);
        Assert.Equal(TimeSpan.FromHours(25), toamna.PanaLa - toamna.DeLa);
    }

    [Fact]
    public void OraCareNuExistaPrimavara_EsteCititaCaSiCumCeasulNuArFiFostDatInainte()
    {
        // On 28 March 2027 the clocks jump from 03:00 to 04:00, so the local times 03:00-03:59 do not exist.
        // Each of them is read one hour earlier (as if the clock had not moved yet).
        Assert.Equal(Utc(2027, 3, 28, 0, 0), Romania.InUtc(Local(2027, 3, 28, 3, 0)));
        Assert.Equal(Utc(2027, 3, 28, 0, 30), Romania.InUtc(Local(2027, 3, 28, 3, 30)));
        Assert.Equal(Utc(2027, 3, 28, 0, 59), Romania.InUtc(Local(2027, 3, 28, 3, 59)));

        // the times around the gap are read normally
        Assert.Equal(Utc(2027, 3, 28, 0, 30), Romania.InUtc(Local(2027, 3, 28, 2, 30)));  // 02:30 EET
        Assert.Equal(Utc(2027, 3, 28, 1, 30), Romania.InUtc(Local(2027, 3, 28, 4, 30)));  // 04:30 EEST
    }

    [Fact]
    public void OraDinNoapteaInCareSeDaCeasulInapoi_PrimesteUnMoment_Valid()
    {
        // On 31 October 2027 the clocks go from 04:00 back to 03:00, so the local times 03:00-03:59 occur twice.
        // An action proposed for 03:30 that night must still get an instant (either reading is acceptable).
        var utc = Romania.InUtc(Local(2027, 10, 31, 3, 30));

        Assert.Equal(DateTimeKind.Utc, utc.Kind);
        Assert.Contains(utc, new[] { Utc(2027, 10, 31, 0, 30), Utc(2027, 10, 31, 1, 30) });
    }
}
