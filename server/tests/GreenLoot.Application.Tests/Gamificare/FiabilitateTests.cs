using GreenLoot.Application.Gamificare;
using GreenLoot.Domain.Enums;

namespace GreenLoot.Application.Tests.Gamificare;

// The reliability index (report 3.5.7, p.10): R = (V + 1) / (V + A + 0,5·T + 1) over the last 10 closed
// enrollments, where V = validated presences, A = absences, T = withdrawals less than 24 hours before the start.
// The "+1" keeps a new volunteer from starting at 0/0. The index does not change XP and gates the badge
// "De încredere" (R >= 0,9 and at least 5 validated participations, report 3.5.6).
//
// Fiabilitate.Calculeaza receives the enrollments already selected. The window of 10 and the 24-hour rule are
// in the query of IncarcaAsync and need MySQL (see the notes); only the calculation is checked here.
public class FiabilitateTests
{
    private static DateTime Ziua(int zi) => new(2027, 3, zi, 9, 0, 0, DateTimeKind.Utc);

    private static Fiabilitate.InscriereIncheiata Validata(int zi) => new() { Status = StatusInscriere.VALIDAT, Inceput = Ziua(zi) };

    private static Fiabilitate.InscriereIncheiata Absenta(int zi) => new() { Status = StatusInscriere.ABSENT, Inceput = Ziua(zi) };

    // withdrawn three hours before the start: one of the T withdrawals
    private static Fiabilitate.InscriereIncheiata RetrasaTarziu(int zi) => new()
    {
        Status = StatusInscriere.RETRAS, Inceput = Ziua(zi), RetrasLa = Ziua(zi).AddHours(-3)
    };

    private static List<Fiabilitate.InscriereIncheiata> Inscriseri(int validate, int absente, int retraseriTarzii)
    {
        var zi = 1;
        List<Fiabilitate.InscriereIncheiata> lista = [];
        for (var i = 0; i < validate; i++) lista.Add(Validata(zi++));
        for (var i = 0; i < absente; i++) lista.Add(Absenta(zi++));
        for (var i = 0; i < retraseriTarzii; i++) lista.Add(RetrasaTarziu(zi++));
        return lista;
    }

    // the formula of the report, written separately from the production code
    private static decimal Raport(int validate, int absente, int retraseriTarzii) =>
        (validate + 1) / (validate + absente + 0.5m * retraseriTarzii + 1);

    // R rounded to three decimals (10/11 becomes 0,909)
    private static decimal Rotunjit(decimal valoare) => decimal.Round(valoare, 3, MidpointRounding.AwayFromZero);

    [Fact]
    public void Fereastra_EsteDeZeceInscrieriIncheiate() => Assert.Equal(10, Fiabilitate.Fereastra);

    [Fact]
    public void VoluntarulFaraInscrieriIncheiate_PornesteDeLaIndiceleUnu()
    {
        // "Termenul „+1" evită ca un voluntar nou să pornească de la un indice extrem": (0 + 1) / (0 + 0 + 0 + 1)
        Assert.Equal(1m, Fiabilitate.Calculeaza(Inscriseri(0, 0, 0)));
    }

    // SEC-15: a late withdrawal stays recorded (retras_la) through a re-enrolment, and the index counts it
    // by that date whatever the status is now. The rows built above all have status RETRAS, so they passed
    // unchanged under the old status-based rule; this one tells the two rules apart.
    [Fact]
    public void RetragereaTarzieAUneiInscrieriReinscriseSiValidate_ConteazaDeopotrivaCaPrezentaSiCaRetragere()
    {
        var reinscrisa = new Fiabilitate.InscriereIncheiata
        {
            Status = StatusInscriere.VALIDAT, Inceput = Ziua(1), RetrasLa = Ziua(1).AddHours(-3)
        };

        // (1 + 1) / (1 + 0,5·1 + 1) = 2/2,5; counted by status only it would be 1
        Assert.Equal(0.8m, Fiabilitate.Calculeaza([reinscrisa]));
    }

    [Fact]
    public void RetragereaDinTimp_NuSeNumara_IndiferentDeStatusulDeAcum()
    {
        // withdrawn 30 hours before the start, then enrolled again and absent: one of the A absences only
        var reinscrisa = new Fiabilitate.InscriereIncheiata
        {
            Status = StatusInscriere.ABSENT, Inceput = Ziua(1), RetrasLa = Ziua(1).AddHours(-30)
        };

        // 1 / (0 + 1 + 1)
        Assert.Equal(0.5m, Fiabilitate.Calculeaza([reinscrisa]));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(5)]
    [InlineData(10)]
    public void PrezenteleValidate_NuScadIndicele(int validate)
    {
        // (V + 1) / (V + 1)
        Assert.Equal(1m, Fiabilitate.Calculeaza(Inscriseri(validate, 0, 0)));
    }

    [Theory]
    [InlineData(9, 1, 0, 909)]    // 10/11: one absence
    [InlineData(8, 2, 0, 818)]    // 9/11
    [InlineData(0, 10, 0, 91)]    // 1/11: absences only
    [InlineData(9, 0, 1, 952)]    // 10/10,5: a late withdrawal counts half
    [InlineData(8, 0, 2, 900)]    // 9/10
    [InlineData(5, 3, 2, 600)]    // 6/10
    [InlineData(0, 0, 10, 167)]   // 1/6
    public void Indicele_UrmeazaFormulaaDinRaport(int validate, int absente, int retraseriTarzii, int asteptatPeMie)
    {
        // R = (V + 1) / (V + A + 0,5·T + 1)
        var r = Fiabilitate.Calculeaza(Inscriseri(validate, absente, retraseriTarzii));

        Assert.Equal(asteptatPeMie / 1000m, Rotunjit(r));
    }

    [Fact]
    public void OptPrezenteValidateSiDouaRetrageriTarzii_DauExactPragulInsigneiDeIncredere()
    {
        // "De încredere: R >= 0,9 și cel puțin 5 participări validate" (3.5.6): (8 + 1) / (8 + 0,5·2 + 1) = 9/10,
        // with the eight validated participations covering the minimum of five
        var r = Fiabilitate.Calculeaza(Inscriseri(8, 0, 2));

        Assert.Equal(0.9m, r);
        Assert.True(r >= 0.9m);
    }

    [Fact]
    public void Indicele_NuDepindeDeOrdineaInscrierilor()
    {
        List<Fiabilitate.InscriereIncheiata> inscrieri =
        [
            Validata(1), Absenta(2), Validata(3), RetrasaTarziu(4), Absenta(5), RetrasaTarziu(6)
        ];

        var r = Fiabilitate.Calculeaza(inscrieri);

        Assert.Equal(r, Fiabilitate.Calculeaza(inscrieri.OrderByDescending(i => i.Inceput)));
        Assert.Equal(r, Fiabilitate.Calculeaza(inscrieri.OrderBy(i => i.Status)));
    }

    [Fact]
    public void Indicele_EsteFormulaRaportului_OrigineZeroPanaLaUnu_PentruOriceCombinatieDinFereastra()
    {
        // every mix of at most 10 closed enrollments (286 combinations)
        for (var v = 0; v <= Fiabilitate.Fereastra; v++)
            for (var a = 0; v + a <= Fiabilitate.Fereastra; a++)
                for (var t = 0; v + a + t <= Fiabilitate.Fereastra; t++)
                {
                    var r = Fiabilitate.Calculeaza(Inscriseri(v, a, t));

                    Assert.Equal(Raport(v, a, t), r);
                    Assert.True(r > 0m && r <= 1m, $"R for V={v}, A={a}, T={t} must be above 0 and at most 1, got {r}");
                }
    }

    [Fact]
    public void AbsentaScadeIndiceul_RetragereaTarzieConteazaJumatate_PrezentaValidataNuIlScade()
    {
        // consequences of the formula of the report, for every mix of at most 9 closed enrollments
        for (var v = 0; v < Fiabilitate.Fereastra; v++)
            for (var a = 0; v + a < Fiabilitate.Fereastra; a++)
                for (var t = 0; v + a + t < Fiabilitate.Fereastra; t++)
                {
                    var r = Fiabilitate.Calculeaza(Inscriseri(v, a, t));
                    var cuAbsenta = Fiabilitate.Calculeaza(Inscriseri(v, a + 1, t));
                    var cuRetragere = Fiabilitate.Calculeaza(Inscriseri(v, a, t + 1));
                    var cuPrezenta = Fiabilitate.Calculeaza(Inscriseri(v + 1, a, t));

                    Assert.True(cuAbsenta < r, $"an absence lowers R for V={v}, A={a}, T={t}");
                    Assert.True(cuAbsenta < cuRetragere && cuRetragere < r,
                        $"a late withdrawal counts half an absence for V={v}, A={a}, T={t}");
                    Assert.True(cuPrezenta >= r, $"a validated presence does not lower R for V={v}, A={a}, T={t}");
                }
    }
}
