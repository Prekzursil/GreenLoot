using System.Globalization;
using System.Text;
using GreenLoot.Application.Common;
using GreenLoot.Application.Istoric;

namespace GreenLoot.Application.Tests.Istoric;

// The CSV export of the history (CF-V17), written by CsvIstoric from the participations of GET /api/eu/istoric.
// The format: ";" between fields, CRLF at the end of every row, a UTF-8 BOM at the start, numbers in the
// integers in the invariant format, hours with a decimal comma in quotes, dates as yyyy-MM-dd in the application time zone (Europe/Bucharest by default), text
// fields quoted when needed and protected against formulas. The query that loads the history needs MySQL.
public class CsvIstoricTests
{
    private static readonly FusOrar Fus = FusOrar.Prestabilit;

    // 01:30 at night in Romania on the 16th
    private static readonly DateTime Noaptea = new(2026, 12, 15, 23, 30, 0, DateTimeKind.Utc);

    private const string Antet = "Acțiune;Oraș;Organizație;Data acțiunii;Ore validate;XP;Detalii XP;Frunze;Nota ta";

    private const string Titulescu = "Ecologizare în Parcul Titulescu;Brașov;Sibiu Verde;2026-11-10;\"5,7\";102;"
                                      + "Participare 77, Explorator 15, Impact 10;10;";

    private const string Carol = "Ecologizare în Parcul Carol;București;Asociația Verde Urban;2026-12-10;\"4,0\";100;"
                                  + "Participare 60, Primul pas 30, Impact 10;10;";

    private static ParticipareIstoricDto Participare(
        string titlu = "Ecologizare în Parcul Carol",
        string oras = "București",
        string organizatie = "Asociația Verde Urban",
        DateTime? inceput = null,
        decimal ore = 4.0m,
        int xp = 100,
        int frunze = 10,
        int? nota = null) => new()
    {
        Titlu = titlu,
        Oras = oras,
        Organizatie = organizatie,
        Inceput = inceput ?? new DateTime(2026, 12, 10, 7, 0, 0, DateTimeKind.Utc),
        Ore = ore,
        Xp = xp,
        Frunze = frunze,
        Nota = nota
    };

    // the same participation, with its XP on each motive
    private static ParticipareIstoricDto CuXp(ParticipareIstoricDto p, params (string Eticheta, int Xp)[] detalii)
    {
        p.Detalii = [.. detalii.Select(d => new XpPeMotivDto { Eticheta = d.Eticheta, Xp = d.Xp })];
        return p;
    }

    private static CsvIstoric.Rezultat Scrie(params ParticipareIstoricDto[] participari) =>
        CsvIstoric.Scrie(participari, Noaptea, Fus);

    // the text of the file, without the BOM
    private static string Text(CsvIstoric.Rezultat r) =>
        Encoding.UTF8.GetString(r.Octeti).TrimStart('\uFEFF');

    // the data row of a file with one participation
    private static string Rand(ParticipareIstoricDto p)
    {
        var text = Text(Scrie(p));
        return text[Antet.Length..].Trim('\r', '\n');
    }

    // ---------- the file ----------

    [Fact]
    public void FisierulIncepeCuBomulUtf8_EsteTextCsvSiPoartaNumeleZileiCererii()
    {
        var r = Scrie(Participare());

        Assert.Equal([0xEF, 0xBB, 0xBF], r.Octeti.Take(3));
        Assert.Equal("text/csv; charset=utf-8", CsvIstoric.TipContinut);
        Assert.Equal("greenloot-istoric-2026-12-16.csv", r.NumeFisier);
    }

    [Fact]
    public void AntetulAtasamentului_EsteCelDinSpecificatie_CuNumeleIntreGhilimele()
    {
        // attachment; filename="greenloot-istoric-<day>.csv", with nothing added to it
        Assert.Equal("attachment; filename=\"greenloot-istoric-2026-12-16.csv\"",
            CsvIstoric.AntetAtasament("greenloot-istoric-2026-12-16.csv"));
    }

    [Fact]
    public void IstoriculGol_AreDoarRandulDeAntet()
    {
        var text = Text(Scrie());

        Assert.Equal(Antet + "\r\n", text);
        Assert.Equal(CsvIstoric.Antet, Antet.Split(';'));
    }

    [Fact]
    public void FiecareParticipare_EsteUnRand_CuCampurileIstoricului_InOrdineaPrimita()
    {
        var text = Text(Scrie(
            CuXp(Participare(titlu: "Ecologizare în Parcul Titulescu", oras: "Brașov", organizatie: "Sibiu Verde",
                    inceput: new DateTime(2026, 11, 10, 7, 0, 0, DateTimeKind.Utc), ore: 5.7m, xp: 102),
                ("Participare", 77), ("Explorator", 15), ("Impact", 10)),
            CuXp(Participare(), ("Participare", 60), ("Primul pas", 30), ("Impact", 10)),
            Participare(titlu: "A treia", nota: 5)));

        Assert.Equal(Antet + "\r\n" + Titulescu + "\r\n" + Carol + "\r\n"
                     + "A treia;București;Asociația Verde Urban;2026-12-10;\"4,0\";100;;10;5\r\n", text);
    }

    // ---------- numbers and dates ----------

    [Fact]
    public void Numerele_SeScriuInFormatInvariant_CuPunctZecimal_IndiferentDeLimbaServerului()
    {
        var cultura = CultureInfo.CurrentCulture;
        try
        {
            // Romanian writes the decimal comma; the file must not
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("ro-RO");

            Assert.Contains(";\"5,7\";102;", Rand(Participare(ore: 5.7m, xp: 102)));
            Assert.Equal(Carol, Rand(CuXp(Participare(), ("Participare", 60), ("Primul pas", 30), ("Impact", 10))));
        }
        finally
        {
            CultureInfo.CurrentCulture = cultura;
        }
    }

    [Fact]
    public void NumereleNegative_SeScriuCaAtare_FaraApostrof()
    {
        // a negative number is a number, not a formula: the XP and the XP on a motive stay negative
        Assert.Equal("Ecologizare în Parcul Carol;București;Asociația Verde Urban;2026-12-10;\"4,0\";-15;Participare -15;10;",
            Rand(CuXp(Participare(xp: -15), ("Participare", -15))));
    }

    [Fact]
    public void DataActiunii_EsteZiuaDinFusulOrarAlAplicatiei_NuZiuaDinUtc()
    {
        // 23:30 UTC on the 15th is already the 16th in Romania
        Assert.StartsWith("Ecologizare în Parcul Carol;București;Asociația Verde Urban;2026-12-16;", Rand(Participare(inceput: Noaptea)));
    }

    // ---------- text fields ----------

    [Theory]
    [InlineData("a;b", "\"a;b\"")]
    [InlineData("a\"b", "\"a\"\"b\"")]
    [InlineData("a\nb", "\"a\nb\"")]
    [InlineData("a\rb", "\"a\rb\"")]
    [InlineData("a\r\nb", "\"a\r\nb\"")]
    public void CampulCuSeparatorGhilimeleSauRandNou_SePuneIntreGhilimele_CuGhilimealeleDublate(string camp, string asteptat)
    {
        Assert.Equal(asteptat, CsvIstoric.Celula(camp));
    }

    [Theory]
    [InlineData("")]
    [InlineData("Ecologizare în Parcul Carol")]
    [InlineData("Râmnicu Vâlcea")]
    [InlineData("5 km")]
    [InlineData("a-b")]
    [InlineData("'deja apostrofat")]
    public void CampulSimplu_RamaneNeschimbat(string camp)
    {
        Assert.Equal(camp, CsvIstoric.Celula(camp));
    }

    [Fact]
    public void CampulLipsa_EsteGol()
    {
        Assert.Equal("", CsvIstoric.Celula(null));

        // no title and no city: the first two fields are empty and stay empty
        Assert.Equal(";;Asociația Verde Urban;2026-12-10;\"4,0\";100;;10;", Rand(Participare(titlu: "", oras: "")));
    }

    // ---------- CSV injection ----------

    [Theory]
    [InlineData("=SUM(A1:A9)", "'=SUM(A1:A9)")]
    [InlineData("+1", "'+1")]
    [InlineData("-2", "'-2")]
    [InlineData("@x", "'@x")]
    [InlineData("  =1", "'  =1")]           // after spaces
    [InlineData("\t+1", "'\t+1")]           // after a tab
    [InlineData("\r\n-1", "\"'\r\n-1\"")]   // after a line break (quoted because of the line break)
    public void CampulCareIncepeCuSemnDeFormula_PrimesteApostrofInFata(string camp, string asteptat)
    {
        Assert.Equal(asteptat, CsvIstoric.Celula(camp));
    }

    [Theory]
    [InlineData("București")]
    [InlineData("5 km")]
    [InlineData("Colectare - primăvara")]
    [InlineData("a=b")]
    public void TextulCareNuIncepeCuSemnDeFormula_NuPrimesteApostrof(string camp)
    {
        Assert.Equal(camp, CsvIstoric.Celula(camp));
    }

    [Fact]
    public void CampulCuFormulaSiGhilimele_EsteApostrofitSiIntreGhilimele()
    {
        Assert.Equal("\"'=1+1\"\"x\"", CsvIstoric.Celula("=1+1\"x"));
    }

    [Fact]
    public void TitlulCareArFiFormulaInExcel_ApareCaTextInFisier()
    {
        Assert.StartsWith("'=HIJTITLU;București;Asociația Verde Urban;2026-12-10;\"4,0\";100;;10;", Rand(Participare(titlu: "=HIJTITLU")));
    }

    // ---------- the XP details and the rating ----------

    [Fact]
    public void DetaliileXp_StauIntrUnSingurCamp_EtichetaSiValoareaDespartitePrinVirgula()
    {
        Assert.Equal("Ecologizare în Parcul Carol;București;Asociația Verde Urban;2026-12-10;\"4,0\";97;Participare 77, Explorator 15, Evaluare 5;10;",
            Rand(CuXp(Participare(xp: 97), ("Participare", 77), ("Explorator", 15), ("Evaluare", 5))));
    }

    [Fact]
    public void NotaLipsa_RamaneCampGol_IarNotaData_SeScrie()
    {
        Assert.EndsWith(";10;", Rand(Participare()));
        Assert.EndsWith(";10;5", Rand(Participare(nota: 5)));
    }
}
