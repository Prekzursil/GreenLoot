using GreenLoot.Application.AdminConturi;
using GreenLoot.Application.Auth;
using GreenLoot.Application.Common;
using GreenLoot.Application.Moderare;
using GreenLoot.Domain.Enums;

namespace GreenLoot.Application.Tests.AdminConturi;

// The other pure rules of the administrator's account slice, next to the suspension rule (ReguliSuspendareTests)
// and the list (ReguliListaUtilizatoriTests): the preconditions of the reactivation, of the unlocking and of the
// password reset, each on a snapshot of the account (ContAdmin), and the texts of the requests (the reason of
// the suspension, the fields of a new administrator).
public class ReguliAdminConturiTests
{
    private static readonly Guid IdAdmin = new("00000000-0000-0000-0000-000000000001");
    private static readonly DateTimeOffset Acum = new(2026, 12, 17, 10, 0, 0, TimeSpan.Zero);

    private static ContAdmin Cont(
        RolUtilizator rol = RolUtilizator.VOLUNTAR, StatusUtilizator status = StatusUtilizator.ACTIV,
        DateTimeOffset? blocatPanaLa = null, Guid? id = null) =>
        new(id ?? Guid.NewGuid(), "cont@greenloot.test", "Popescu", "Ana", rol, status, DateTime.UtcNow,
            blocatPanaLa, true);

    private static void EConflict(RezultatModerare? refuz) =>
        Assert.Equal(TipRezultatModerare.Conflict, Assert.IsType<RezultatModerare>(refuz).Tip);

    // ---------- reactivation: only from SUSPENDAT ----------

    [Theory]
    [InlineData(RolUtilizator.VOLUNTAR)]
    [InlineData(RolUtilizator.COORDONATOR)]
    [InlineData(RolUtilizator.ADMIN)]
    public void Reactivarea_ContSuspendatDeOriceRol_EPermis(RolUtilizator rol)
    {
        Assert.Null(ReguliAdminConturi.VerificaReactivarea(Cont(rol, StatusUtilizator.SUSPENDAT)));
    }

    [Theory]
    [InlineData(StatusUtilizator.ACTIV)]
    [InlineData(StatusUtilizator.STERS)]
    public void Reactivarea_ContCareNuESuspendat_EConflict(StatusUtilizator status)
    {
        EConflict(ReguliAdminConturi.VerificaReactivarea(Cont(status: status)));
    }

    [Fact]
    public void Reactivarea_ContLipsa_ENegasit()
    {
        Assert.Equal(TipRezultatModerare.Negasit, ReguliAdminConturi.VerificaReactivarea(null)!.Tip);
    }

    // ---------- unlocking: only while the lockout end lies in the future ----------

    [Fact]
    public void Deblocarea_TermenulDeBlocareInViitor_EPermis()
    {
        Assert.Null(ReguliAdminConturi.VerificaDeblocarea(Cont(blocatPanaLa: Acum.AddMinutes(1)), Acum));
        Assert.Null(ReguliAdminConturi.VerificaDeblocarea(Cont(blocatPanaLa: Acum.AddSeconds(1)), Acum));
    }

    [Fact]
    public void Deblocarea_ContCareNuEBlocat_EConflict()
    {
        // never locked
        EConflict(ReguliAdminConturi.VerificaDeblocarea(Cont(), Acum));
        // a lockout whose end has passed
        EConflict(ReguliAdminConturi.VerificaDeblocarea(Cont(blocatPanaLa: Acum.AddSeconds(-1)), Acum));
        // exactly at the end: no longer in the future
        EConflict(ReguliAdminConturi.VerificaDeblocarea(Cont(blocatPanaLa: Acum), Acum));
    }

    [Fact]
    public void Deblocarea_ContLipsa_ENegasit()
    {
        Assert.Equal(TipRezultatModerare.Negasit, ReguliAdminConturi.VerificaDeblocarea(null, Acum)!.Tip);
    }

    // ---------- password reset: any account but SISTEM and the acting administrator ----------

    [Theory]
    [InlineData(RolUtilizator.VOLUNTAR, StatusUtilizator.ACTIV)]
    [InlineData(RolUtilizator.COORDONATOR, StatusUtilizator.ACTIV)]
    [InlineData(RolUtilizator.ADMIN, StatusUtilizator.ACTIV)]          // another administrator
    [InlineData(RolUtilizator.VOLUNTAR, StatusUtilizator.SUSPENDAT)]   // the state does not matter here
    public void ResetareaParolei_ContInAfaraDeSISTEMSiDePropriulCont_EPermis(RolUtilizator rol, StatusUtilizator status)
    {
        Assert.Null(ReguliAdminConturi.VerificaResetareaParolei(Cont(rol, status), IdAdmin));
    }

    [Fact]
    public void ResetareaParolei_PropriulContSiSISTEM_SuntRefuzate()
    {
        EConflict(ReguliAdminConturi.VerificaResetareaParolei(Cont(RolUtilizator.ADMIN, id: IdAdmin), IdAdmin));
        EConflict(ReguliAdminConturi.VerificaResetareaParolei(Cont(RolUtilizator.SISTEM), IdAdmin));
        Assert.Equal(TipRezultatModerare.Negasit, ReguliAdminConturi.VerificaResetareaParolei(null, IdAdmin)!.Tip);
    }

    // ---------- the reason of the suspension: 1 to 500 characters after trimming ----------

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Motivul_LipsaSauDoarSpatii_ERefuzatCu400PeCampulMotiv(string? motiv)
    {
        var eroare = Assert.Throws<EroareRegulaAfaceri>(() => ReguliAdminConturi.ValideazaMotivul(motiv));

        Assert.Equal(400, eroare.StatusCode);
        Assert.Equal(new[] { nameof(SuspendareRequest.Motiv) }, eroare.Erori!.Keys);
        Assert.Contains("obligatoriu", eroare.Erori[nameof(SuspendareRequest.Motiv)][0], StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Motivul_DeLa1La500DeCaractereEAceptat_PesteERefuzat()
    {
        ReguliAdminConturi.ValideazaMotivul("a");
        ReguliAdminConturi.ValideazaMotivul(new string('m', 500));
        ReguliAdminConturi.ValideazaMotivul($"   {new string('m', 500)}   ");   // the bound counts after trimming

        var eroare = Assert.Throws<EroareRegulaAfaceri>(() => ReguliAdminConturi.ValideazaMotivul(new string('m', 501)));
        Assert.Equal(new[] { nameof(SuspendareRequest.Motiv) }, eroare.Erori!.Keys);
    }

    // ---------- the fields of a new administrator ----------

    [Fact]
    public void Administratorul_CampurileCorecte_NuDauErori()
    {
        var erori = ReguliAdminConturi.EroriAdministrator(new CreareAdministratorRequest
        {
            Nume = "  Popescu ", Prenume = "Dana", Email = " admin.nou@greenloot.test ", OrasId = 1
        });

        Assert.Empty(erori);
    }

    [Fact]
    public void Administratorul_NumeleSiPrenumele_GoaleSauPeste60DeCaractere_EroriPeCampulLor()
    {
        static Dictionary<string, string[]> Erori(string? nume, string? prenume) =>
            ReguliAdminConturi.EroriAdministrator(new CreareAdministratorRequest
            {
                Nume = nume!, Prenume = prenume!, Email = "a@greenloot.test", OrasId = 1
            });

        Assert.Equal(new[] { nameof(CreareAdministratorRequest.Nume) }, Erori("   ", "Dana").Keys);
        Assert.Equal(new[] { nameof(CreareAdministratorRequest.Prenume) }, Erori("Popescu", "").Keys);
        Assert.Equal(
            new[] { nameof(CreareAdministratorRequest.Nume), nameof(CreareAdministratorRequest.Prenume) },
            Erori(new string('n', 61), new string('p', 61)).Keys.OrderBy(k => k, StringComparer.Ordinal));

        // 60 is still accepted
        Assert.Empty(Erori(new string('n', 60), new string('p', 60)));
    }

    [Theory]
    [InlineData(null, "E-mailul este obligatoriu.")]
    [InlineData("   ", "E-mailul este obligatoriu.")]
    [InlineData("dana", "E-mailul nu este valid.")]
    [InlineData("dana@", "E-mailul nu este valid.")]
    public void Administratorul_EmailulLipsaSauNeformat_EroarePeCampulEmail(string? email, string mesaj)
    {
        var erori = ReguliAdminConturi.EroriAdministrator(new CreareAdministratorRequest
        {
            Nume = "Popescu", Prenume = "Dana", Email = email!, OrasId = 1
        });

        Assert.Equal(new[] { nameof(CreareAdministratorRequest.Email) }, erori.Keys);
        Assert.Equal(new[] { mesaj }, erori[nameof(CreareAdministratorRequest.Email)]);
    }

    [Fact]
    public void Administratorul_EmailulPeste256DeCaractere_ERefuzat_CelDe256Nu()
    {
        static string[]? EroriEmail(string email) =>
            ReguliAdminConturi.EroriAdministrator(new CreareAdministratorRequest
            {
                Nume = "Popescu", Prenume = "Dana", Email = email, OrasId = 1
            }).GetValueOrDefault(nameof(CreareAdministratorRequest.Email));

        var local = new string('d', 256 - "@greenloot.test".Length);

        Assert.Null(EroriEmail($"{local}@greenloot.test"));           // 256 characters: still accepted
        Assert.NotNull(EroriEmail($"{local}x@greenloot.test"));       // 257
    }

    [Fact]
    public void Administratorul_OrasulLipsa_EroarePeCampulOrasId()
    {
        var erori = ReguliAdminConturi.EroriAdministrator(new CreareAdministratorRequest
        {
            Nume = "Popescu", Prenume = "Dana", Email = "dana@greenloot.test"
        });

        Assert.Equal(new[] { nameof(CreareAdministratorRequest.OrasId) }, erori.Keys);
    }

    [Fact]
    public void Administratorul_MaiMulteCampuriGresite_ToateErorileOData()
    {
        var erori = ReguliAdminConturi.EroriAdministrator(new CreareAdministratorRequest { Email = "dana" });

        string[] asteptate =
        [
            nameof(CreareAdministratorRequest.Nume), nameof(CreareAdministratorRequest.Prenume),
            nameof(CreareAdministratorRequest.Email), nameof(CreareAdministratorRequest.OrasId)
        ];

        Assert.Equal(asteptate.OrderBy(k => k, StringComparer.Ordinal), erori.Keys.OrderBy(k => k, StringComparer.Ordinal));
        Assert.All(erori.Values, mesaje => Assert.NotEmpty(mesaje));
    }
}
