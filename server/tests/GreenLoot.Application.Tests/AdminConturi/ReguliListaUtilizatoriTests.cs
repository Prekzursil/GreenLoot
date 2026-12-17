using GreenLoot.Application.AdminConturi;
using GreenLoot.Application.Auth;
using GreenLoot.Application.Common;
using GreenLoot.Domain.Enums;

namespace GreenLoot.Application.Tests.AdminConturi;

// The validation of the administrator's account list (GET api/admin/utilizatori) as a pure function. The query
// string values stay text, so a page that is not a number, a page size out of its bounds (1 to 100), a role or
// a status that is not a name of the enum and a search longer than 100 characters are each refused with 400 and
// the error on their field; missing values take the defaults (page 1, 20 per page, no search, no filter).
public class ReguliListaUtilizatoriTests
{
    private static FiltruConturi Valideaza(
        string? cautare = null, string? pag = null, string? pePagina = null, string? rol = null, string? status = null) =>
        ReguliAdminConturi.ValideazaLista(new ListaUtilizatoriRequest
        {
            Cautare = cautare, Pag = pag, PePagina = pePagina, Rol = rol, Status = status
        });

    // the refusal of a request: 400, with the errors on the given fields and nowhere else
    private static EroareRegulaAfaceri Refuzul(Action cerere, params string[] campuri)
    {
        var eroare = Assert.Throws<EroareRegulaAfaceri>(cerere);

        Assert.Equal(400, eroare.StatusCode);
        Assert.NotNull(eroare.Erori);
        Assert.Equal(campuri.OrderBy(c => c, StringComparer.Ordinal), eroare.Erori!.Keys.OrderBy(c => c, StringComparer.Ordinal));
        Assert.All(eroare.Erori!.Values, mesaje => Assert.NotEmpty(mesaje));
        return eroare;
    }

    // ---------- the defaults ----------

    [Fact]
    public void CerereaFaraValori_DaPrimaPaginaCu20DeConturi_FaraCautareSiFaraFiltre()
    {
        var filtru = Valideaza();

        Assert.Equal(new FiltruConturi(null, 1, 20, null, null), filtru);
    }

    [Fact]
    public void ValorileGoale_PrinSpatiiSauLipsite_SeIauCaNefiindDate()
    {
        var filtru = Valideaza(cautare: "", pag: "  ", pePagina: "", rol: "", status: "   ");

        Assert.Equal(new FiltruConturi(null, 1, 20, null, null), filtru);
    }

    // ---------- the page ----------

    [Theory]
    [InlineData("0", false)]          // before the first page
    [InlineData("-1", false)]
    [InlineData("1", true)]           // the first page
    [InlineData("2", true)]
    [InlineData("2147483647", true)]  // the largest page: nothing overflows
    [InlineData("2147483648", false)]
    [InlineData("abc", false)]        // not a whole number
    [InlineData("1.0", false)]
    [InlineData("+1", false)]
    public void Pagina_EsteUnNumarIntregDeCelPutin1(string pag, bool acceptata)
    {
        if (acceptata)
        {
            Assert.Equal(int.Parse(pag), Valideaza(pag: pag).Pag);
        }
        else
        {
            Refuzul(() => Valideaza(pag: pag), nameof(ListaUtilizatoriRequest.Pag));
        }
    }

    [Fact]
    public void PaginaCuSpatiiDeLaCapete_SeCurata()
    {
        Assert.Equal(3, Valideaza(pag: " 3 ").Pag);
    }

    // ---------- the page size ----------

    [Theory]
    [InlineData("0", false)]    // under the bound
    [InlineData("1", true)]     // the lower bound
    [InlineData("20", true)]
    [InlineData("100", true)]   // the upper bound
    [InlineData("101", false)]  // over the bound
    [InlineData("1000", false)]
    [InlineData("-5", false)]
    [InlineData("abc", false)]  // not a whole number
    public void PePagina_EsteUnNumarIntregIntre1Si100(string pePagina, bool acceptata)
    {
        if (acceptata)
        {
            Assert.Equal(int.Parse(pePagina), Valideaza(pePagina: pePagina).PePagina);
        }
        else
        {
            Refuzul(() => Valideaza(pePagina: pePagina), nameof(ListaUtilizatoriRequest.PePagina));
        }
    }

    [Fact]
    public void PaginaSiMarimea_GresiteAmandoua_AmbeleErori_InRaspuns()
    {
        Refuzul(() => Valideaza(pag: "0", pePagina: "101"),
            nameof(ListaUtilizatoriRequest.Pag), nameof(ListaUtilizatoriRequest.PePagina));
    }

    // ---------- the search ----------

    [Fact]
    public void Cautarea_SeCurataDeSpatiileDeLaCapate_SiTextulFaraNimicNUSeCauta()
    {
        Assert.Equal("ana", Valideaza(cautare: "  ana  ").Cautare);
        Assert.Null(Valideaza(cautare: "     ").Cautare);
    }

    [Fact]
    public void Cautarea_De100DeCaractereEAceptata_PesteERefuzata()
    {
        var suta = new string('a', 100);

        Assert.Equal(suta, Valideaza(cautare: suta).Cautare);
        Assert.Equal(suta, Valideaza(cautare: $"  {suta}  ").Cautare);   // the bound counts after trimming
        Refuzul(() => Valideaza(cautare: suta + "a"), nameof(ListaUtilizatoriRequest.Cautare));
    }

    // ---------- the role and the status ----------

    [Theory]
    [InlineData("VOLUNTAR", RolUtilizator.VOLUNTAR)]
    [InlineData("coordonator", RolUtilizator.COORDONATOR)]   // the name, whatever the case
    [InlineData("Admin", RolUtilizator.ADMIN)]
    [InlineData("sistem", RolUtilizator.SISTEM)]             // a name of the enum: the list then stays empty
    public void Rolul_EsteNumeleUnuiMembruAlEnumului(string rol, RolUtilizator asteptat)
    {
        Assert.Equal(asteptat, Valideaza(rol: rol).Rol);
    }

    [Theory]
    [InlineData("ACTIV", StatusUtilizator.ACTIV)]
    [InlineData("suspendat", StatusUtilizator.SUSPENDAT)]
    [InlineData("Sters", StatusUtilizator.STERS)]
    public void Starea_EsteNumeleUnuiMembruAlEnumului(string status, StatusUtilizator asteptat)
    {
        Assert.Equal(asteptat, Valideaza(status: status).Status);
    }

    [Theory]
    [InlineData("ADMINX")]
    [InlineData("1")]         // the number of a member is not its name
    [InlineData("VOLUNTI")]
    public void RolulCareNuENumeDeMembru_ERefuzat(string rol)
    {
        Refuzul(() => Valideaza(rol: rol), nameof(ListaUtilizatoriRequest.Rol));
    }

    [Theory]
    [InlineData("stersa")]
    [InlineData("2")]
    [InlineData("IN_ASTEPTARE")]   // a name of another enum
    public void StareaCareNuENumeDeMembru_ERefuzata(string status)
    {
        Refuzul(() => Valideaza(status: status), nameof(ListaUtilizatoriRequest.Status));
    }

    [Fact]
    public void FiltreleSeCombinaCuPaginarea_SiErorileFiltrelorAparImpreuna()
    {
        var filtru = Valideaza(cautare: "popescu", pag: "2", pePagina: "50", rol: "VOLUNTAR", status: "SUSPENDAT");

        Assert.Equal(new FiltruConturi("popescu", 2, 50, RolUtilizator.VOLUNTAR, StatusUtilizator.SUSPENDAT), filtru);
        Refuzul(() => Valideaza(rol: "x", status: "y"),
            nameof(ListaUtilizatoriRequest.Rol), nameof(ListaUtilizatoriRequest.Status));
    }
}
