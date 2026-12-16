using GreenLoot.Application.Gamificare;
using GreenLoot.Domain.Enums;

namespace GreenLoot.Application.Tests.Gamificare;

// The monthly series (design report 3.5.4, ActualizeazaSeria, p.9): the consecutive months, ending in a
// given month, in which the volunteer had a validated participation. It is recomputed from the history,
// so the order in which validations arrive does not matter.
public class SerieLunaraTests
{
    private static DateTime Luna(int luna, int an = 2026) => new(an, luna, 1, 0, 0, 0, DateTimeKind.Utc);

    // ---------- PanaLa: the series that ends in a given month ----------

    [Fact]
    public void Scenariul8_SeriaDinNoiembrieSiDecembrie_Este2()
    {
        // Scenario 8 step 5 (demo scenarios p.10): "seria lunara este 2 (noiembrie, decembrie),
        // deci multiplicatorul este 1,1".
        var luni = new[] { Luna(11), Luna(12) };

        Assert.Equal(2, SerieLunara.PanaLa(luni, Luna(12)));
    }

    [Fact]
    public void Raportul35111_SeriaDinOctombrieSiNoiembrie_Este2_InOctombrie1()
    {
        var luni = new[] { Luna(10), Luna(11) };

        Assert.Equal(1, SerieLunara.PanaLa(luni, Luna(10)));
        Assert.Equal(2, SerieLunara.PanaLa(luni, Luna(11)));
    }

    [Theory]
    [InlineData(new[] { 10, 11, 12 }, 12, 3)] // three consecutive months (the "Fidel" badge threshold)
    [InlineData(new[] { 10, 12 }, 12, 1)]     // November without participation: the series restarts
    [InlineData(new[] { 10, 11 }, 12, 0)]     // the asked month has no participation: no series
    [InlineData(new[] { 10 }, 10, 1)]
    [InlineData(new[] { 12 }, 10, 0)]         // a later participation does not count for an earlier month
    [InlineData(new[] { 10, 10, 11 }, 11, 2)] // two participations in one month count as one month
    public void PanaLa_NumaraDoarLunileConsecutiveCareSeTerminInLunaCeruta(int[] luniCuParticipare, int lunaCeruta, int serie)
    {
        var luni = luniCuParticipare.Select(l => Luna(l));

        Assert.Equal(serie, SerieLunara.PanaLa(luni, Luna(lunaCeruta)));
    }

    [Fact]
    public void PanaLa_NuDepindeDeOrdineaInCareVinValidarile()
    {
        // "Se calculeaza din istoric, deci ramane corecta si cand validarile vin in alta ordine decat actiunile"
        DateTime[] cronologic = [Luna(10), Luna(11), Luna(12)];
        DateTime[] invers = [Luna(12), Luna(10), Luna(11)];

        Assert.Equal(3, SerieLunara.PanaLa(cronologic, Luna(12)));
        Assert.Equal(3, SerieLunara.PanaLa(invers, Luna(12)));
    }

    [Fact]
    public void PanaLa_TreceCorectPrinSchimbareaAnului()
    {
        DateTime[] luni = [Luna(11, 2026), Luna(12, 2026), Luna(1, 2027)];

        Assert.Equal(3, SerieLunara.PanaLa(luni, Luna(1, 2027)));
        Assert.Equal(2, SerieLunara.PanaLa(luni, Luna(12, 2026)));
        Assert.Equal(0, SerieLunara.PanaLa(luni, Luna(2, 2027)));
        Assert.Equal(1, SerieLunara.PanaLa([Luna(12, 2026), Luna(2, 2027)], Luna(2, 2027)));
    }

    [Fact]
    public void PanaLa_FaraParticipari_Este0()
    {
        Assert.Equal(0, SerieLunara.PanaLa([], Luna(12)));
    }

    // ---------- Actuala: the series that is alive today (E14) ----------

    [Fact]
    public void E14_DupaOLunaFaraParticipare_SeriaRevineLa0()
    {
        // E14 (report 3.5.3, p.7): "Trecerea unei luni fara participare validata: seria lunara revine la 0".
        // A series that ended in November is still alive in December, and is gone in January.
        var luni = new[] { Luna(10), Luna(11) };

        Assert.Equal(2, SerieLunara.Actuala(luni, new DateTime(2026, 11, 30, 23, 59, 59, DateTimeKind.Utc)));
        Assert.Equal(2, SerieLunara.Actuala(luni, new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc)));
        Assert.Equal(2, SerieLunara.Actuala(luni, new DateTime(2026, 12, 31, 12, 0, 0, DateTimeKind.Utc)));
        Assert.Equal(0, SerieLunara.Actuala(luni, new DateTime(2027, 1, 1, 0, 0, 0, DateTimeKind.Utc)));
    }

    [Theory]
    [InlineData(new[] { 10, 11, 12 }, 12, 3)] // it ends in the current month
    [InlineData(new[] { 11 }, 12, 1)]         // it ended last month: still alive
    [InlineData(new[] { 12 }, 12, 1)]
    [InlineData(new[] { 9, 10 }, 12, 0)]      // it ended two months ago
    [InlineData(new[] { 1, 2 }, 12, 0)]
    public void Actuala_EsteSeriaCareSeTerminaInLunaCurenta_SauInCeaTrecuta(int[] luniCuParticipare, int lunaCurenta, int serie)
    {
        var azi = new DateTime(2026, lunaCurenta, 15, 10, 0, 0, DateTimeKind.Utc);
        var luni = luniCuParticipare.Select(l => Luna(l));

        Assert.Equal(serie, SerieLunara.Actuala(luni, azi));
    }

    [Fact]
    public void Actuala_FaraParticipari_Este0()
    {
        Assert.Equal(0, SerieLunara.Actuala([], new DateTime(2026, 12, 15, 10, 0, 0, DateTimeKind.Utc)));
    }

    // ---------- The series feeds the multiplier ----------

    [Theory]
    [InlineData(new[] { 11, 12 }, 12, 66)]  // scenario 8: series 2 -> base 66 for 4 h
    [InlineData(new[] { 10, 11, 12 }, 12, 72)] // with a third consecutive month the multiplier is 1,2
    [InlineData(new[] { 10, 12 }, 12, 60)]  // a broken series is like the first month
    public void SeriaCalculataDinIstoric_DaMultiplicatorulDinCalcul(int[] luniCuParticipare, int lunaActiunii, int baza)
    {
        var serie = SerieLunara.PanaLa(luniCuParticipare.Select(l => Luna(l)), Luna(lunaActiunii));
        var rezultat = CalculXp.Calculeaza(
            new IntrareCalcul(OreValidate: 4m, DurataOre: 4m, Serie: serie, PrimaParticipare: false, AltOras: false,
                KgPeParticipant: 0m, XpDejaInZi: 0),
            ParametriDocumentati.Raport354());

        Assert.Equal(baza, rezultat.Xp.Single().Xp);
        Assert.Equal(MotivTranzactie.PARTICIPARE, rezultat.Xp.Single().Motiv);
    }
}
