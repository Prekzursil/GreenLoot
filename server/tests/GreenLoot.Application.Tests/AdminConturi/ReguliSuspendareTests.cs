using GreenLoot.Application.AdminConturi;
using GreenLoot.Application.Auth;
using GreenLoot.Application.Moderare;
using GreenLoot.Domain.Enums;

namespace GreenLoot.Application.Tests.AdminConturi;

// The suspension rule of an account as a pure function (POST api/admin/utilizatori/{id}/suspendare): allowed for
// an active volunteer, coordinator or another administrator; refused for the acting administrator's own
// account, for SISTEM and for an account that is already suspended or deleted. A missing account is "not
// found" (404); every other refusal is a conflict (409).
public class ReguliSuspendareTests
{
    private static readonly Guid IdAdmin = new("00000000-0000-0000-0000-000000000001");

    private static ContAdmin Cont(
        RolUtilizator rol = RolUtilizator.VOLUNTAR, StatusUtilizator status = StatusUtilizator.ACTIV, Guid? id = null) =>
        new(id ?? Guid.NewGuid(), "cont@greenloot.test", "Popescu", "Ana", rol, status, DateTime.UtcNow, null, true);

    private static void Conflict(RezultatModerare? refuz) =>
        Assert.Equal(TipRezultatModerare.Conflict, Assert.IsType<RezultatModerare>(refuz).Tip);

    // ---------- allowed ----------

    [Theory]
    [InlineData(RolUtilizator.VOLUNTAR)]
    [InlineData(RolUtilizator.COORDONATOR)]
    [InlineData(RolUtilizator.ADMIN)]   // another administrator, not the acting one
    public void ContulActivDeOriceRolInAfaraDeSISTEM_SePoateSuspenda(RolUtilizator rol)
    {
        Assert.Null(ReguliAdminConturi.VerificaSuspendarea(Cont(rol), IdAdmin));
    }

    // ---------- refused ----------

    [Fact]
    public void PropriulContAlAdministratorului_NuSePoateSuspenda()
    {
        Conflict(ReguliAdminConturi.VerificaSuspendarea(Cont(RolUtilizator.ADMIN, id: IdAdmin), IdAdmin));
    }

    [Fact]
    public void ContulSISTEM_NuSePoateSuspenda()
    {
        Conflict(ReguliAdminConturi.VerificaSuspendarea(Cont(RolUtilizator.SISTEM), IdAdmin));
    }

    [Fact]
    public void ContulDejaSuspendat_NuSePoateSuspendaIncaOData()
    {
        var refuz = ReguliAdminConturi.VerificaSuspendarea(Cont(status: StatusUtilizator.SUSPENDAT), IdAdmin);

        Conflict(refuz);
        Assert.Contains("suspendat", refuz!.Mesaj, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void ContulSters_NuSePoateSuspenda()
    {
        Conflict(ReguliAdminConturi.VerificaSuspendarea(Cont(status: StatusUtilizator.STERS), IdAdmin));
    }

    [Fact]
    public void ContulLipsa_ENegasit()
    {
        var refuz = ReguliAdminConturi.VerificaSuspendarea(null, IdAdmin);

        Assert.Equal(TipRezultatModerare.Negasit, refuz!.Tip);
        Assert.Equal(ReguliAdminConturi.ContNegasit, refuz.Mesaj);
    }

    [Fact]
    public void OriceRefuzAreUnMesajPentruAdministrator()
    {
        ContAdmin[] refuzate =
        [
            Cont(RolUtilizator.ADMIN, id: IdAdmin),
            Cont(RolUtilizator.SISTEM),
            Cont(status: StatusUtilizator.SUSPENDAT),
            Cont(status: StatusUtilizator.STERS),
        ];

        Assert.All(refuzate, cont => Assert.False(string.IsNullOrWhiteSpace(
            ReguliAdminConturi.VerificaSuspendarea(cont, IdAdmin)?.Mesaj)));
    }
}
