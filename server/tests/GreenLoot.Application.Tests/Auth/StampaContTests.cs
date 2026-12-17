using System.Text.Json;
using GreenLoot.Application.Auth;
using Microsoft.AspNetCore.Mvc;

namespace GreenLoot.Application.Tests.Auth;

// The security stamp of an account as pure rules (StampaCont): the comparison of the token stamp with the
// stamp of the account, which StareContMiddleware makes at every authorised request; the mark that asks for
// a change of the password; and the paths that pass while the mark is there. The middleware itself and the
// 403 answer need the HTTP host and stay with the API suites.
public class StampaContTests
{
    private const string Stampa = "A1B2C3D4E5F6A7B8C9D0E1F2A3B4C5D";

    // ---------- the comparison of the stamps ----------

    [Fact]
    public void StampleEgale_Corespund()
    {
        Assert.True(StampaCont.Corespunde(Stampa, Stampa));
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData(null, "")]
    [InlineData("", null)]
    [InlineData("", "")]
    public void OValoareLipsaSiUnaGoala_SuntAcelasiLucru(string? dinToken, string? aContului)
    {
        Assert.True(StampaCont.Corespunde(dinToken, aContului));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void TokenFaraStampa_EsteRefuzatPentruUnContCareAreStampa(string? dinToken)
    {
        // a token issued before the stamp was carried by the tokens
        Assert.False(StampaCont.Corespunde(dinToken, Stampa));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void TokenCuOStampa_EsteRefuzatPentruUnContCareNAreNiciuna(string? aContului)
    {
        Assert.False(StampaCont.Corespunde(Stampa, aContului));
    }

    [Fact]
    public void AltaStampa_EsteRefuzata()
    {
        Assert.False(StampaCont.Corespunde(Stampa + "x", Stampa));
        Assert.False(StampaCont.Corespunde("x" + Stampa, Stampa));
        Assert.False(StampaCont.Corespunde(Stampa[..^1], Stampa));
    }

    [Fact]
    public void Comparatia_EsteOrdinala_NuTineSeamaDeMajuscule()
    {
        Assert.False(StampaCont.Corespunde(Stampa.ToLowerInvariant(), Stampa));
    }

    [Fact]
    public void TokenurileDeDinainteaSchimbariiParolei_NuMaiCorespund_DupaSchimbare()
    {
        // the two states of an account around a password change: its tokens keep the stamp of before
        var inainte = StampaCont.CuParolaDeSchimbat();
        var dupa = "o alta valoare, cea scrisa de Identity la schimbarea parolei";

        Assert.True(StampaCont.Corespunde(inainte, inainte));
        Assert.False(StampaCont.Corespunde(inainte, dupa));
        Assert.True(StampaCont.Corespunde(dupa, dupa));
    }

    // ---------- the mark that asks for a change of the password ----------

    [Fact]
    public void Prefixul_EsteCelDinContract()
    {
        Assert.Equal("reset:", StampaCont.PrefixParolaDeSchimbat);
    }

    [Fact]
    public void OStampaMarcataIncepeCuPrefixul()
    {
        Assert.True(StampaCont.CereSchimbareaParolei("reset:abc"));
        Assert.True(StampaCont.CereSchimbareaParolei("reset:"));

        Assert.False(StampaCont.CereSchimbareaParolei("abc"));
        Assert.False(StampaCont.CereSchimbareaParolei("xreset:abc"));
        Assert.False(StampaCont.CereSchimbareaParolei("reset"));
        Assert.False(StampaCont.CereSchimbareaParolei("RESET:abc"));
        Assert.False(StampaCont.CereSchimbareaParolei(""));
        Assert.False(StampaCont.CereSchimbareaParolei(null));
    }

    [Fact]
    public void StampaMarcata_ArePrefixulSiOValoareNouaDeFiecareData()
    {
        var valori = Enumerable.Range(0, 50).Select(_ => StampaCont.CuParolaDeSchimbat()).ToArray();

        Assert.Equal(valori.Length, valori.Distinct().Count());
        Assert.All(valori, v =>
        {
            Assert.StartsWith(StampaCont.PrefixParolaDeSchimbat, v, StringComparison.Ordinal);
            Assert.True(v.Length > StampaCont.PrefixParolaDeSchimbat.Length, v);
            Assert.True(StampaCont.CereSchimbareaParolei(v), v);
        });
    }

    [Fact]
    public void Refuzul_PoartaMarcajulDinContractulCuClientul()
    {
        // the client task looks for this field and this value in the 403 answer
        Assert.Equal("cod", StampaCont.CampMarcaj);
        Assert.Equal("parola_de_schimbat", StampaCont.MarcajParolaDeSchimbat);
        Assert.False(string.IsNullOrWhiteSpace(StampaCont.MesajParolaDeSchimbat));
    }

    [Fact]
    public void Marcajul_ApareInRaspunsul403_CampDeSineStatator()
    {
        // the answer StareContMiddleware writes for a marked account: the ProblemDetails of a locked account
        // (the message as title and as detail) plus the mark; with the options of the API the mark stays a field
        // of its own at the top level, which is where the client looks for it
        var raspuns = new ProblemDetails
        {
            Status = 403,
            Title = StampaCont.MesajParolaDeSchimbat,
            Detail = StampaCont.MesajParolaDeSchimbat,
            Extensions = { [StampaCont.CampMarcaj] = StampaCont.MarcajParolaDeSchimbat }
        };

        var json = JsonSerializer.SerializeToElement(raspuns, new JsonSerializerOptions(JsonSerializerDefaults.Web));

        Assert.Equal(403, json.GetProperty("status").GetInt32());
        Assert.Equal(StampaCont.MesajParolaDeSchimbat, json.GetProperty("title").GetString());
        Assert.Equal(StampaCont.MesajParolaDeSchimbat, json.GetProperty("detail").GetString());
        Assert.Equal(StampaCont.MarcajParolaDeSchimbat, json.GetProperty(StampaCont.CampMarcaj).GetString());
        Assert.Equal(4, json.EnumerateObject().Count());
    }

    // ---------- the paths that pass with a generated password ----------

    [Theory]
    [InlineData("GET", "/api/cont")]                          // the account page
    [InlineData("GET", "/api/cont/")]
    [InlineData("GET", "/API/CONT")]                          // as routing matches: any letter case
    [InlineData("get", "/api/cont")]
    [InlineData("PUT", "/api/cont/parola")]                   // the change of the password
    [InlineData("PUT", "/api/cont/parola/")]
    [InlineData("put", "/Api/Cont/Parola")]
    [InlineData("GET", "/api/eu/notificari")]                 // the bell, under its path
    [InlineData("GET", "/api/eu/notificari/")]
    [InlineData("GET", "/api/eu/notificari/necitite")]
    [InlineData("POST", "/api/eu/notificari/12/citita")]
    [InlineData("POST", "/api/eu/notificari/citite")]
    [InlineData("DELETE", "/api/eu/NOTIFICARI/orice")]        // anything under the path
    public void CuParolaGenerata_TrecPaginaContuluiSchimbareaParoleiSiNotificarile(string metoda, string cale)
    {
        Assert.True(StampaCont.TreceCuParolaDeSchimbat(cale, metoda), $"{metoda} {cale}");
    }

    [Theory]
    [InlineData("PUT", "/api/cont")]                          // the name and the city of the account
    [InlineData("POST", "/api/cont")]
    [InlineData("DELETE", "/api/cont")]
    [InlineData("PATCH", "/api/cont")]
    [InlineData("GET", "/api/cont/parola")]                   // the password path, with another method
    [InlineData("POST", "/api/cont/parola")]
    [InlineData("PATCH", "/api/cont/parola")]
    [InlineData("PUT", "/api/cont%2Fparola")]                 // a slash written escaped is not a separator
    [InlineData("PUT", "/api/cont/parola/x")]
    [InlineData("PUT", "/api/contx/parola")]
    [InlineData("GET", "/api/eu/progres")]
    [InlineData("GET", "/api/eu/istoric")]
    [InlineData("GET", "/api/eu/inscrieri")]
    [InlineData("GET", "/api/eu/insigne")]
    [InlineData("GET", "/api/eu/notificarix")]                // longer path that only starts with the same letters
    [InlineData("GET", "/api/eu/notificari-x")]
    [InlineData("GET", "/api/eu")]
    [InlineData("GET", "/api/admin/utilizatori")]
    [InlineData("POST", "/api/admin/utilizatori/00000000-0000-0000-0000-000000000001/suspendare")]
    [InlineData("GET", "/api/admin/cereri-coordonator")]
    [InlineData("POST", "/api/actiuni")]
    [InlineData("GET", "/api/coordonator/scor")]
    [InlineData("GET", "/")]
    [InlineData("GET", "")]
    public void CuParolaGenerata_CelelalteCaiAutorizate_SuntRefuzate(string metoda, string cale)
    {
        Assert.False(StampaCont.TreceCuParolaDeSchimbat(cale, metoda), $"{metoda} {cale}");
    }

    [Fact]
    public void CuParolaGenerata_OCaleLipsaNuiNicioCaleCareTrece()
    {
        Assert.False(StampaCont.TreceCuParolaDeSchimbat(null, "GET"));
        Assert.False(StampaCont.TreceCuParolaDeSchimbat(null, "PUT"));
        Assert.False(StampaCont.TreceCuParolaDeSchimbat(null, null));
    }

    [Fact]
    public void CuParolaGenerata_PaginaContuluiSiParolaCerMetodaLor_NotificarileTrecCuOrice()
    {
        Assert.False(StampaCont.TreceCuParolaDeSchimbat("/api/cont", null));
        Assert.False(StampaCont.TreceCuParolaDeSchimbat("/api/cont/parola", null));
        Assert.True(StampaCont.TreceCuParolaDeSchimbat("/api/eu/notificari", null));
    }
}
