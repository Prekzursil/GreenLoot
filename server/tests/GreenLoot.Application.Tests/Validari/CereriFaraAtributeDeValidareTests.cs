using System.ComponentModel.DataAnnotations;
using System.Reflection;
using GreenLoot.Application.AdminConturi;
using GreenLoot.Application.Common;
using GreenLoot.Application.Moderare;

namespace GreenLoot.Application.Tests.Validari;

// The requests whose texts the services check themselves, without data annotations (unlike the requests of
// DtoValidareTests). These texts are nullable on purpose: declared without "?" (or with [Required]), [ApiController]
// would answer a JSON null with the framework's own message, in English, before the Romanian rule of the service
// runs (a finding of the quality review of the account slice). So the shape is checked here (a nullable text,
// no validation attribute) together with the rule that must answer a null value: 400, the message in Romanian,
// on the key of its field.
public class CereriFaraAtributeDeValidareTests
{
    private static EroareRegulaAfaceri Refuzul(Action regula) => Assert.Throws<EroareRegulaAfaceri>(regula);

    // ---------- the shape: a nullable text, no validation attribute ----------

    public static TheoryData<Type, string> Textele => new()
    {
        { typeof(SuspendareRequest), nameof(SuspendareRequest.Motiv) },
        { typeof(CreareAdministratorRequest), nameof(CreareAdministratorRequest.Nume) },
        { typeof(CreareAdministratorRequest), nameof(CreareAdministratorRequest.Prenume) },
        { typeof(CreareAdministratorRequest), nameof(CreareAdministratorRequest.Email) },
        { typeof(RetragereRequest), nameof(RetragereRequest.Motiv) },
    };

    [Theory]
    [MemberData(nameof(Textele))]
    public void Textul_ENullable_SiFaraAtributeDeValidare(Type cerere, string camp)
    {
        var proprietate = cerere.GetProperty(camp);
        Assert.NotNull(proprietate);

        Assert.Equal(typeof(string), proprietate.PropertyType);
        Assert.Equal(NullabilityState.Nullable, new NullabilityInfoContext().Create(proprietate).WriteState);
        Assert.Empty(proprietate.GetCustomAttributes<ValidationAttribute>());
    }

    // ---------- the rule answers a null value in Romanian, on the key of its field ----------

    [Fact]
    public void MotivulSuspendariiLipsa_EroareaInRomanaPeCampulMotiv()
    {
        var eroare = Refuzul(() => ReguliAdminConturi.ValideazaMotivul(null));

        Assert.Equal(400, eroare.StatusCode);
        Assert.Equal(new[] { nameof(SuspendareRequest.Motiv) }, eroare.Erori!.Keys);
        Assert.Equal("Motivul suspendării este obligatoriu.", eroare.Erori[nameof(SuspendareRequest.Motiv)][0]);
    }

    [Fact]
    public void MotivulRetrageriiLipsa_EroareaInRomanaPeCampulMotiv()
    {
        var eroare = Refuzul(() => ReguliModerare.VerificaMotivulRetragerii(null));

        Assert.Equal(400, eroare.StatusCode);
        Assert.Equal(new[] { nameof(RetragereRequest.Motiv) }, eroare.Erori!.Keys);
        Assert.Equal("Motivul retragerii este obligatoriu.", eroare.Erori[nameof(RetragereRequest.Motiv)][0]);
    }

    [Fact]
    public void NumeleSiPrenumeleLipsa_EroareaInRomanaPeCampulLor()
    {
        var erori = ReguliAdminConturi.EroriAdministrator(
            new CreareAdministratorRequest { Email = "dana@greenloot.test", OrasId = 1 });

        Assert.Equal(
            new[] { nameof(CreareAdministratorRequest.Nume), nameof(CreareAdministratorRequest.Prenume) },
            erori.Keys.Order(StringComparer.Ordinal));
        Assert.Equal("Numele este obligatoriu.", erori[nameof(CreareAdministratorRequest.Nume)][0]);
        Assert.Equal("Prenumele este obligatoriu.", erori[nameof(CreareAdministratorRequest.Prenume)][0]);
    }

    [Fact]
    public void EmailulLipsa_EroareaInRomanaPeCampulEmail()
    {
        var erori = ReguliAdminConturi.EroriAdministrator(
            new CreareAdministratorRequest { Nume = "Popescu", Prenume = "Dana", OrasId = 1 });

        Assert.Equal(new[] { nameof(CreareAdministratorRequest.Email) }, erori.Keys);
        Assert.Equal("E-mailul este obligatoriu.", erori[nameof(CreareAdministratorRequest.Email)][0]);
    }
}
