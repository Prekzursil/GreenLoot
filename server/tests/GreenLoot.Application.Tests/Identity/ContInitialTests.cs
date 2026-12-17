using System.Text.Json;
using GreenLoot.Infrastructure.Identity;
using GreenLoot.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GreenLoot.Application.Tests.Identity;

// The two settings of the first administrator of a database without one (Admin:Email and Admin:Parola), as the
// pure pairing rule of ContInitial.Setarile, which the start-up reads through SetariPlatforma: both are given
// or neither; a value that is empty or made of blanks counts as not given (an environment variable passed
// without a value); the address loses the blanks at its ends as at registration and the password is kept
// exactly as it was given; one without the other throws at start-up with a message that names both settings.
// The password is refused when it is longer than at a registration (ContInitial.EroareLungimeParola).
// The creation also leaves one entry in the audit journal. The entry is staged on a context that is never
// connected to a database, so what it holds is checked here. The creation of the account itself, the writing
// of the account and of the entry together in one transaction, and the yielding of an instance that lost the
// race against another one started at the same time, need the database.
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

    // ---------- the length of the password, as at a registration ----------

    [Theory]
    [InlineData(1)]
    [InlineData(127)]
    [InlineData(128)]
    public void ParolaPanaLaLungimeaMaxima_EstePrimita(int lungime)
    {
        Assert.Null(ContInitial.EroareLungimeParola(new string('a', lungime)));
    }

    [Fact]
    public void ParolaMaiLungaDecatLaInregistrare_EsteRefuzataPrinUnMesajCareNumesteSetareaSiNuSpuneParola()
    {
        // the cap of a registration (InregistrareRequest) and of a change of the password
        Assert.Equal(128, ContInitial.LungimeMaximaParola);
        var parola = new string('a', ContInitial.LungimeMaximaParola + 1);

        var eroare = ContInitial.EroareLungimeParola(parola);

        Assert.Equal($"{ContInitial.CheieParola} poate avea cel mult {ContInitial.LungimeMaximaParola} de caractere.", eroare);
        Assert.DoesNotContain(parola, eroare, StringComparison.Ordinal);
    }

    // ---------- the entry the creation leaves in the audit journal ----------

    [Fact]
    public void Crearea_LasaOIntrareInJurnal_DespreNoulCont_CuOperatiaCreariiSiAutorulSistem()
    {
        var idSistem = Guid.NewGuid();
        var idCont = Guid.NewGuid();
        using var db = ContextFaraConexiune();

        ContInitial.JurnalizeazaCrearea(db, idSistem, idCont, Adresa);

        // one entry, not saved yet, on the point of being inserted
        var intrare = Assert.Single(db.JurnalAudit.Local);
        Assert.Equal(EntityState.Added, db.Entry(intrare).State);
        Assert.Equal(idSistem, intrare.ActorId);
        Assert.Equal("CREARE_ADMINISTRATOR", intrare.Operatie);
        Assert.Equal("utilizator", intrare.Entitate);
        Assert.Equal(idCont.ToString(), intrare.EntitateId);
    }

    [Fact]
    public void Detaliile_TinNumaiAdresaSiMarcajulPornirii()
    {
        using var db = ContextFaraConexiune();

        ContInitial.JurnalizeazaCrearea(db, Guid.NewGuid(), Guid.NewGuid(), Adresa);

        var detalii = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(Assert.Single(db.JurnalAudit.Local).Detalii)!;

        // the address and the start-up marker are all there is. The method is given no password: none can reach
        // the journal through it
        Assert.Equal(new[] { "email", "laPornire" }, detalii.Keys.Order(StringComparer.Ordinal).ToArray());
        Assert.Equal(Adresa, detalii["email"].GetString());
        Assert.True(detalii["laPornire"].GetBoolean());
    }

    // a context that is never connected to a database (nothing listens on port 1 and no account is named): it
    // only holds the entry that the journal is staged as
    private static GreenLootDbContext ContextFaraConexiune()
    {
        var optiuni = new DbContextOptionsBuilder<GreenLootDbContext>()
            .UseMySql("Server=127.0.0.1;Port=1;Database=greenloot_nu_se_conecteaza", new MySqlServerVersion(new Version(8, 4, 0)))
            .UseSnakeCaseNamingConvention()
            .Options;

        return new GreenLootDbContext(optiuni);
    }
}
