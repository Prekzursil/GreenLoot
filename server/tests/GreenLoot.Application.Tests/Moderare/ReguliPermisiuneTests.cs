using GreenLoot.Application.Auth;
using GreenLoot.Application.Common;
using GreenLoot.Application.Moderare;
using GreenLoot.Domain.Entities;
using GreenLoot.Domain.Enums;

namespace GreenLoot.Application.Tests.Moderare;

// Giving and taking the permission to publish without moderation (POST api/admin/coordonatori/{id}/publicare-directa)
// as pure rules: the profile must exist (404), its request approved, the account a coordinator's and neither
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

    [Theory]
    [InlineData(false)]         // taken from one who does not have it
    [InlineData(true)]          // given to one who already has it
    public void ValoareaPeCareOAreDeja_ERefuzataCaConflict(bool are)
    {
        var refuz = ReguliModerare.VerificaPermisiunea(Profil(poatePublicaDirect: are), Cont(), are);

        Conflict(refuz);
        Assert.Contains(are ? "deja" : "nu are", refuz!.Mesaj, StringComparison.Ordinal);
    }

    // ---------- refused ----------

    [Fact]
    public void CoordonatorulLipsa_ENegasit()
    {
        var refuz = ReguliModerare.VerificaPermisiunea(null, null, true);

        Assert.Equal(TipRezultatModerare.Negasit, refuz!.Tip);
        Assert.Equal("Coordonatorul nu a fost găsit.", refuz.Mesaj);
    }

    [Theory]
    [InlineData(StatusCerereCoordonator.IN_ASTEPTARE)]
    [InlineData(StatusCerereCoordonator.RESPINS)]
    public void CerereaNeaprobata_ERefuzataCaConflict(StatusCerereCoordonator cerere)
    {
        Conflict(ReguliModerare.VerificaPermisiunea(Profil(cerere), Cont(), true));
    }

    [Fact]
    public void ContulLipsa_ERefuzatCaConflict()
    {
        Conflict(ReguliModerare.VerificaPermisiunea(Profil(), null, true));
    }

    [Theory]
    [InlineData(RolUtilizator.VOLUNTAR)]
    [InlineData(RolUtilizator.ADMIN)]
    [InlineData(RolUtilizator.SISTEM)]
    public void ContulCareNuEDeCoordonator_ERefuzatCaConflict(RolUtilizator rol)
    {
        Conflict(ReguliModerare.VerificaPermisiunea(Profil(), Cont(rol), true));
    }

    [Theory]
    [InlineData(StatusUtilizator.SUSPENDAT)]
    [InlineData(StatusUtilizator.STERS)]
    public void ContulSuspendatSauSters_ERefuzatCaConflict(StatusUtilizator status)
    {
        var refuz = ReguliModerare.VerificaPermisiunea(Profil(poatePublicaDirect: true), Cont(status: status), false);

        Conflict(refuz);
        Assert.Contains(status == StatusUtilizator.SUSPENDAT ? "suspendat" : "șters", refuz!.Mesaj, StringComparison.Ordinal);
    }

    [Fact]
    public void OriceRefuzAreUnMesajPentruAdministrator()
    {
        (ProfilCoordonator? Profil, ProfilCont? Cont)[] refuzate =
        [
            (null, null),
            (Profil(StatusCerereCoordonator.RESPINS), Cont()),
            (Profil(), null),
            (Profil(), Cont(RolUtilizator.VOLUNTAR)),
            (Profil(), Cont(status: StatusUtilizator.SUSPENDAT)),
            (Profil(), Cont(status: StatusUtilizator.STERS)),
            (Profil(poatePublicaDirect: true), Cont()),
        ];

        Assert.All(refuzate, c =>
            Assert.False(string.IsNullOrWhiteSpace(ReguliModerare.VerificaPermisiunea(c.Profil, c.Cont, true)?.Mesaj)));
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
