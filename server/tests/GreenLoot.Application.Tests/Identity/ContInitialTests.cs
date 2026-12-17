using GreenLoot.Infrastructure.Identity;

namespace GreenLoot.Application.Tests.Identity;

// The two settings of the first administrator of a database without one (Admin:Email and Admin:Parola), as the
// pure pairing rule of ContInitial.Setarile, which the start-up reads through SetariPlatforma: both are given
// or neither; a value that is empty or made of blanks counts as not given (an environment variable passed
// without a value); the address loses the blanks at its ends as at registration and the password is kept
// exactly as it was given; one without the other throws at start-up with a message that names both settings.
// The creation of the account itself needs the database.
public class ContInitialTests
{
    private const string Adresa = "administrator@greenloot.test";
    private const string Parola = "O-parola-aleasa-de-operator-1!";

    [Fact]
    public void Cheile_SuntCeleDinContract()
    {
        Assert.Equal("Admin:Email", ContInitial.CheieEmail);
        Assert.Equal("Admin:Parola", ContInitial.CheieParola);
    }

    [Fact]
    public void AmandouaDate_SeIntorcCuratate()
    {
        var (email, parola) = ContInitial.Setarile($"  {Adresa} ", Parola);

        Assert.Equal(Adresa, email);
        Assert.Equal(Parola, parola);
    }

    [Fact]
    public void Parola_RamaneExactCumAFostData_CuSpatiileDeLaCapeteCuTot()
    {
        var (_, parola) = ContInitial.Setarile(Adresa, $" {Parola} ");

        Assert.Equal($" {Parola} ", parola);
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData("", "")]
    [InlineData("   ", "")]
    [InlineData(null, "  \t ")]
    [InlineData("\t", null)]
    public void NiciunaData_InseamnaAmandouaLipsa(string? email, string? parola)
    {
        var setarile = ContInitial.Setarile(email, parola);

        Assert.Null(setarile.Email);
        Assert.Null(setarile.Parola);
    }

    [Theory]
    [InlineData(Adresa, null)]
    [InlineData(Adresa, "")]
    [InlineData(Adresa, "   ")]
    [InlineData(null, Parola)]
    [InlineData("", Parola)]
    [InlineData("  ", Parola)]
    public void NumaiUnaData_AruncLaPornire_CuUnMesajCareNumesteAmandouaSetarile(string? email, string? parola)
    {
        var eroare = Assert.Throws<InvalidOperationException>(() => ContInitial.Setarile(email, parola));

        Assert.Contains(ContInitial.CheieEmail, eroare.Message, StringComparison.Ordinal);
        Assert.Contains(ContInitial.CheieParola, eroare.Message, StringComparison.Ordinal);
    }
}
