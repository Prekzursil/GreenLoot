using GreenLoot.Application.Auth;
using GreenLoot.Application.Common;
using GreenLoot.Application.Moderare;
using GreenLoot.Domain.Entities;
using GreenLoot.Domain.Enums;

namespace GreenLoot.Application.Tests.Moderare;

// Giving and taking the permission to publish without moderation (POST api/admin/coordonatori/{id}/publicare-directa)
// as pure rules: the profile must exist (404) and its request be approved (409 otherwise). Taking the permission is
// possible whatever the state of the account, suspended or deleted included, so that a coordinator who comes back
// does not publish without moderation; giving it needs in addition an account that is a coordinator's and neither
// suspended nor deleted (409). The value the profile already has is refused too (409), so that the journal holds
// changes only. A request without "permite" is refused (400): silence is not a revocation.
public class ReguliPermisiuneTests
{
    private static ProfilCoordonator Profil(
        StatusCerereCoordonator cerere = StatusCerereCoordonator.APROBAT, bool poatePublicaDirect = false) =>
        new() { StatusCerere = cerere, PoatePublicaDirect = poatePublicaDirect };

    private static ProfilCont Cont(
        RolUtilizator rol = RolUtilizator.COORDONATOR, StatusUtilizator status = StatusUtilizator.ACTIV) =>
        new(Guid.NewGuid(), "coordonator@greenloot.test", "Stan", "Andrei", rol, status, 6, null, DateTime.UtcNow);

    private static void Conflict(RezultatModerare? refuz) =>
        Assert.Equal(TipRezultatModerare.Conflict, Assert.IsType<RezultatModerare>(refuz).Tip);

    // ---------- allowed: only a change ----------

    [Theory]
    [InlineData(false, true)]   // granted to a coordinator without the permission
    [InlineData(true, false)]   // taken from one who has it
    public void SchimbareaValorii_EPermisa(bool are, bool permite)
    {
        Assert.Null(ReguliModerare.VerificaPermisiunea(Profil(poatePublicaDirect: are), Cont(), permite));
    }

    // taking it does not look at the account: suspended or deleted, the permission still goes, so that a
    // coordinator who comes back does not publish without moderation
    [Theory]
    [InlineData(StatusUtilizator.SUSPENDAT)]
    [InlineData(StatusUtilizator.STERS)]
    public void Luarea_SePoateSiLaUnContSuspendatSauSters(StatusUtilizator status)
    {
        Assert.Null(ReguliModerare.VerificaPermisiunea(Profil(poatePublicaDirect: true), Cont(status: status), false));
    }

    [Theory]
    [InlineData(RolUtilizator.VOLUNTAR)]
    [InlineData(RolUtilizator.ADMIN)]
    [InlineData(RolUtilizator.SISTEM)]
    public void Luarea_SePoateSiLaUnContCareNuMaiEDeCoordonator(RolUtilizator rol)
    {
        Assert.Null(ReguliModerare.VerificaPermisiunea(Profil(poatePublicaDirect: true), Cont(rol), false));
    }

    [Fact]
    public void Luarea_SePoateSiFaraCont()
    {
        Assert.Null(ReguliModerare.VerificaPermisiunea(Profil(poatePublicaDirect: true), null, false));
    }

    [Theory]
    [InlineData(false)]         // taken from one who does not have it
    [InlineData(true)]          // given to one who already has it
    public void ValoareaPeCareOAreDeja_ERefuzataCaConflict(bool are)
    {
        var refuz = ReguliModerare.VerificaPermisiunea(Profil(poatePublicaDirect: are), Cont(), are);

        Conflict(refuz);
        Assert.Contains(are ? "deja" : "nu are", refuz!.Mesaj, StringComparison.Ordinal);
    }

    // ---------- refused in both directions ----------

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void CoordonatorulLipsa_ENegasit(bool permite)
    {
        var refuz = ReguliModerare.VerificaPermisiunea(null, null, permite);

        Assert.Equal(TipRezultatModerare.Negasit, refuz!.Tip);
        Assert.Equal("Coordonatorul nu a fost găsit.", refuz.Mesaj);
    }

    // a request that is not approved keeps its profile out of reach; the value asked for would be a change
    [Theory]
    [InlineData(StatusCerereCoordonator.IN_ASTEPTARE, true)]
    [InlineData(StatusCerereCoordonator.IN_ASTEPTARE, false)]
    [InlineData(StatusCerereCoordonator.RESPINS, true)]
    [InlineData(StatusCerereCoordonator.RESPINS, false)]
    public void CerereaNeaprobata_ERefuzataCaConflict(StatusCerereCoordonator cerere, bool permite)
    {
        Conflict(ReguliModerare.VerificaPermisiunea(Profil(cerere, poatePublicaDirect: !permite), Cont(), permite));
    }

    // the value the profile already has is not written again, whatever the state of the account
    [Theory]
    [InlineData(true, true)]     // a suspended account that has the permission: it cannot be given again
    [InlineData(false, false)]   // a suspended account without it: it cannot be taken again
    public void ValoareaDejaTinuta_RamaneUnConflictSiLaUnContSuspendat(bool are, bool permite)
    {
        Conflict(ReguliModerare.VerificaPermisiunea(
            Profil(poatePublicaDirect: are), Cont(status: StatusUtilizator.SUSPENDAT), permite));
    }

    // ---------- refused only when giving ----------

    [Fact]
    public void Darea_FaraCont_ERefuzataCaConflict()
    {
        Conflict(ReguliModerare.VerificaPermisiunea(Profil(), null, true));
    }

    [Theory]
    [InlineData(RolUtilizator.VOLUNTAR)]
    [InlineData(RolUtilizator.ADMIN)]
    [InlineData(RolUtilizator.SISTEM)]
    public void Darea_LaUnContCareNuEDeCoordonator_ERefuzataCaConflict(RolUtilizator rol)
    {
        Conflict(ReguliModerare.VerificaPermisiunea(Profil(), Cont(rol), true));
    }

    [Theory]
    [InlineData(StatusUtilizator.SUSPENDAT)]
    [InlineData(StatusUtilizator.STERS)]
    public void Darea_LaUnContSuspendatSauSters_ERefuzataCaConflict(StatusUtilizator status)
    {
        var refuz = ReguliModerare.VerificaPermisiunea(Profil(), Cont(status: status), true);

        Conflict(refuz);
        Assert.Contains(status == StatusUtilizator.SUSPENDAT ? "suspendat" : "șters", refuz!.Mesaj, StringComparison.Ordinal);
    }

    [Fact]
    public void OriceRefuzAreUnMesajPentruAdministrator()
    {
        (ProfilCoordonator? Profil, ProfilCont? Cont, bool Permite)[] refuzate =
        [
            (null, null, true),
            (null, null, false),
            (Profil(StatusCerereCoordonator.RESPINS), Cont(), true),
            (Profil(StatusCerereCoordonator.RESPINS), Cont(), false),
            (Profil(), null, true),
            (Profil(), Cont(RolUtilizator.VOLUNTAR), true),
            (Profil(), Cont(status: StatusUtilizator.SUSPENDAT), true),
            (Profil(), Cont(status: StatusUtilizator.STERS), true),
            (Profil(poatePublicaDirect: true), Cont(), true),
            (Profil(), Cont(), false),
        ];

        Assert.All(refuzate, c =>
            Assert.False(string.IsNullOrWhiteSpace(ReguliModerare.VerificaPermisiunea(c.Profil, c.Cont, c.Permite)?.Mesaj)));
    }

    // ---------- the request ----------

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void PermiteSpus_ENAcceptat(bool permite)
    {
        ReguliModerare.VerificaPermite(permite);
    }

    [Fact]
    public void PermiteLipsa_ERefuzatCu400PeCampulLui()
    {
        var eroare = Assert.Throws<EroareRegulaAfaceri>(() => ReguliModerare.VerificaPermite(null));

        Assert.Equal(400, eroare.StatusCode);
        Assert.Equal(new[] { nameof(PublicareDirectaRequest.Permite) }, eroare.Erori!.Keys);
        Assert.Contains("Spune", eroare.Erori[nameof(PublicareDirectaRequest.Permite)][0], StringComparison.Ordinal);
    }
}
