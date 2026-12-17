using System.Text;
using GreenLoot.Application.Auth;
using GreenLoot.Domain.Enums;
using GreenLoot.Infrastructure.Identity;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace GreenLoot.Application.Tests.Identity;

// The JWT the API issues (A1): signed with HMAC-SHA256, it carries the user id, e-mail and role, and the
// security stamp of the account when it has one (R-67).
// The claim names are a contract between this service (which writes them) and the API (which reads them):
// Program.cs sets MapInboundClaims = false, NameClaimType = ClaimeToken.Email, RoleClaimType = ClaimeToken.Rol,
// and ClaimsPrincipalExtensions reads ClaimeToken.Id.
public class JwtTokenServiceTests
{
    private const string Emitent = "greenloot-test";
    private const string Public = "greenloot-client-test";

    // a made-up key for this test only (64 characters, the minimum the API asks for at start-up); not a secret
    private static readonly string CheieDeTest = "cheie-de-test-xunit-" + new string('0', 44);

    private static readonly ContUtilizator Ana = new(
        new Guid("6d1c3b7a-5e2f-4c8b-9a01-23456789abcd"), "ana@greenloot.test", "Popescu", "Ana",
        RolUtilizator.VOLUNTAR, StatusUtilizator.ACTIV);

    private static JwtTokenService Serviciu(int expiraOre = 8) => new(Options.Create(new JwtOptions
    {
        Issuer = Emitent,
        Audience = Public,
        Cheie = CheieDeTest,
        ExpiraOre = expiraOre
    }));

    private static TokenValidationParameters ParametriValidare(string cheie) => new()
    {
        ValidIssuer = Emitent,
        ValidAudience = Public,
        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(cheie)),
        ValidateIssuer = true,
        ValidateAudience = true,
        ValidateIssuerSigningKey = true,
        ValidateLifetime = true,
        ClockSkew = TimeSpan.FromSeconds(30)
    };

    // reads the token without validating it (no key, no network)
    private static JsonWebToken Citeste(string token) => (JsonWebToken)new JsonWebTokenHandler().ReadToken(token);

    // the value of the single claim of a type, or null when the token has no such claim
    private static string? Valoare(JsonWebToken token, string tip) =>
        token.Claims.Where(c => c.Type == tip).Select(c => c.Value).SingleOrDefault();

    [Fact]
    public void NumeleClaimurilor_SuntCelePrinCareApiulRecunoasteUtilizatorul()
    {
        Assert.Equal("sub", ClaimeToken.Id);
        Assert.Equal("email", ClaimeToken.Email);
        Assert.Equal("role", ClaimeToken.Rol);
        Assert.Equal("stamp", ClaimeToken.Stamp);
    }

    [Fact]
    public void Tokenul_ContineIdulEmailulSiRolulUtilizatorului()
    {
        var token = Citeste(Serviciu().Genereaza(Ana).Token);

        Assert.Equal(Emitent, token.Issuer);
        Assert.Equal(new[] { Public }, token.Audiences);
        Assert.Equal("HS256", token.Alg);

        Assert.Equal(Ana.Id.ToString(), Valoare(token, ClaimeToken.Id));
        Assert.Equal(Ana.Email, Valoare(token, ClaimeToken.Email));
        Assert.Equal("VOLUNTAR", Valoare(token, ClaimeToken.Rol));
    }

    [Theory]
    [InlineData(RolUtilizator.VOLUNTAR, "VOLUNTAR")]
    [InlineData(RolUtilizator.COORDONATOR, "COORDONATOR")]
    [InlineData(RolUtilizator.ADMIN, "ADMIN")]
    public void RolulDinToken_EsteNumeleRoluluiDinColoanaUtilizatorului(RolUtilizator rol, string text)
    {
        // the role is a column of the user, not an Identity role table
        var token = Citeste(Serviciu().Genereaza(Ana with { Rol = rol }).Token);

        Assert.Equal(text, Valoare(token, ClaimeToken.Rol));
    }

    // ---------- the security stamp (R-67) ----------

    [Theory]
    [InlineData("A1B2C3D4E5F6A7B8C9D0E1F2A3B4C5D")]
    [InlineData("reset:A1B2C3D4E5F6A7B8C9D0E1F2A3B4C5D")]   // the mark of a generated password keeps its colon
    public void Tokenul_ContineStampaContului_CandContulAreUna(string stampa)
    {
        var token = Citeste(Serviciu().Genereaza(Ana with { Stampa = stampa }).Token);

        Assert.Equal(stampa, Valoare(token, ClaimeToken.Stamp));
        Assert.Single(token.Claims, c => c.Type == ClaimeToken.Stamp);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void Tokenul_NuAreClaimulDeStampa_CandContulNuAreStampa(string? stampa)
    {
        // the account built with six arguments, as before the stamp existed
        var token = Citeste(Serviciu().Genereaza(Ana with { Stampa = stampa }).Token);

        Assert.DoesNotContain(token.Claims, c => c.Type == ClaimeToken.Stamp);
    }

    [Fact]
    public async Task StampaDinTokenulValidat_AjungeLaMijloculDeCerereCuNumeleEi()
    {
        // the API validates with MapInboundClaims = false: the claim keeps its raw name, which is what
        // StareContMiddleware reads (the 401 of a token that lost its stamp needs it)
        var handler = new JsonWebTokenHandler { MapInboundClaims = false };
        var token = Serviciu().Genereaza(Ana with { Stampa = "reset:A1B2C3D4" }).Token;

        var rezultat = await handler.ValidateTokenAsync(token, ParametriValidare(CheieDeTest));

        Assert.True(rezultat.IsValid, rezultat.Exception?.ToString());
        Assert.Equal("reset:A1B2C3D4", rezultat.ClaimsIdentity?.FindFirst(ClaimeToken.Stamp)?.Value);
    }

    [Fact]
    public async Task Tokenul_EsteAcceptatCuCheiaCuCareAFostSemnat_SiRefuzatCuAltaCheie()
    {
        var token = Serviciu().Genereaza(Ana).Token;
        var handler = new JsonWebTokenHandler { MapInboundClaims = false }; // as the API configures it

        var acceptat = await handler.ValidateTokenAsync(token, ParametriValidare(CheieDeTest));
        var refuzat = await handler.ValidateTokenAsync(token, ParametriValidare(CheieDeTest + "x"));

        Assert.True(acceptat.IsValid, acceptat.Exception?.ToString());
        Assert.Equal(Ana.Id.ToString(), acceptat.ClaimsIdentity?.FindFirst(ClaimeToken.Id)?.Value);
        Assert.Equal(Ana.Email, acceptat.ClaimsIdentity?.FindFirst(ClaimeToken.Email)?.Value);
        Assert.Equal("VOLUNTAR", acceptat.ClaimsIdentity?.FindFirst(ClaimeToken.Rol)?.Value);

        Assert.False(refuzat.IsValid);
    }

    [Fact]
    public void Tokenul_ExpiraDupaNumarulDeOreDinOptiuni()
    {
        var inainte = DateTime.UtcNow;
        var generat = Serviciu(expiraOre: 2).Genereaza(Ana);
        var dupa = DateTime.UtcNow;

        Assert.InRange(generat.ExpiraLa, inainte.AddHours(2), dupa.AddHours(2));
        Assert.InRange(Citeste(generat.Token).ValidTo,
            inainte.AddHours(2).AddSeconds(-1), dupa.AddHours(2));
    }

    [Fact]
    public void Optiunile_ImplicitTokenulTine8Ore_SectiuneaDeConfiguratieEJwt_SiNuExistaCheieImplicita()
    {
        var optiuni = new JwtOptions();

        Assert.Equal(8, optiuni.ExpiraOre);
        Assert.Equal("Jwt", JwtOptions.Sectiune);
        Assert.Empty(optiuni.Cheie); // no signing key is kept in the repository
    }
}
