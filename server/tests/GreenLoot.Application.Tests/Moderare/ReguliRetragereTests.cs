using GreenLoot.Application.Common;
using GreenLoot.Application.Moderare;
using GreenLoot.Domain.Entities;
using GreenLoot.Domain.Enums;

namespace GreenLoot.Application.Tests.Moderare;

// The retraction of a published action (POST api/admin/actiuni/{id}/retragere) as pure rules: any approved action
// that has not started can be retracted and nothing else can; a missing action is "not found" (404) and every
// other refusal is a conflict (409). The effects follow from the facts of the retraction (how many enrolments were
// active, whether the action had been published directly and whether the coordinator still held the permission),
// and the reason is checked before anything is read. Reading with locks, the journal and the notifications need
// MySQL and stay with tests/admin-moderare.mjs.
public class ReguliRetragereTests
{
    private static readonly DateTime Acum = new(2026, 12, 17, 10, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime Inceput = Acum.AddHours(1);

    private static Actiune OActiune(StatusActiune status = StatusActiune.APROBATA, DateTime? inceput = null) =>
        new() { Status = status, Inceput = inceput ?? Inceput, Sfarsit = (inceput ?? Inceput).AddHours(3) };

    private static void Conflict(RezultatModerare? refuz) =>
        Assert.Equal(TipRezultatModerare.Conflict, Assert.IsType<RezultatModerare>(refuz).Tip);

    // ---------- can the action be retracted? ----------

    [Fact]
    public void ActiuneaAprobataCareNuAInceput_SePoateRetrage()
    {
        Assert.Null(ReguliModerare.VerificaRetragerea(OActiune(), Acum));
    }

    [Theory]
    [InlineData(StatusActiune.PROPUSA)]      // it still waits for moderation: it is rejected, not retracted
    [InlineData(StatusActiune.RESPINSA)]     // already retracted, or rejected
    [InlineData(StatusActiune.ANULATA)]
    [InlineData(StatusActiune.DESFASURATA)]
    [InlineData(StatusActiune.VALIDATA)]
    [InlineData(StatusActiune.NEVALIDATA)]
    public void OriceAltaStareDecatAprobata_NuSePoateRetrage(StatusActiune status)
    {
        Conflict(ReguliModerare.VerificaRetragerea(OActiune(status), Acum));
    }

    [Fact]
    public void ActiuneaAprobataCareAInceput_NuSeMaiPoateRetrage()
    {
        Conflict(ReguliModerare.VerificaRetragerea(OActiune(inceput: Acum), Acum));              // exactly at its start
        Conflict(ReguliModerare.VerificaRetragerea(OActiune(inceput: Acum.AddMinutes(-1)), Acum));
    }

    [Fact]
    public void ActiuneaLipsa_ENegasita()
    {
        var refuz = ReguliModerare.VerificaRetragerea(null, Acum);

        Assert.Equal(TipRezultatModerare.Negasit, refuz!.Tip);
        Assert.Equal("Acțiunea nu a fost găsită.", refuz.Mesaj);
    }

    [Fact]
    public void OriceRefuzAreUnMesajPentruAdministrator()
    {
        Actiune?[] refuzate =
        [
            null,
            OActiune(StatusActiune.PROPUSA),
            OActiune(StatusActiune.RESPINSA),
            OActiune(inceput: Acum),
            OActiune(inceput: Acum.AddDays(-1)),
        ];

        Assert.All(refuzate, a =>
            Assert.False(string.IsNullOrWhiteSpace(ReguliModerare.VerificaRetragerea(a, Acum)?.Mesaj)));
    }

    // ---------- the effects, from the facts ----------

    [Theory]
    [InlineData(0, false, false, 0, false, false)]   // approved through moderation: only the enrolments end
    [InlineData(3, false, false, 3, false, false)]
    [InlineData(0, false, true, 0, false, false)]    // the permission alone is not touched
    [InlineData(0, true, true, 0, true, true)]       // published directly, permission still held: it is taken
    [InlineData(2, true, true, 2, true, true)]
    [InlineData(2, true, false, 2, true, false)]     // published directly, but the permission is already gone
    public void Efectele_UrmarescFaptele(
        int inscrieriActive, bool publicataDirect, bool poatePublicaDirect,
        int inscrieriAnulate, bool publicareDirecta, bool revocaPermisiunea)
    {
        var efecte = ReguliModerare.EfecteleRetragerii(inscrieriActive, publicataDirect, poatePublicaDirect);

        Assert.Equal(new ReguliModerare.EfecteRetragere(inscrieriAnulate, publicareDirecta, revocaPermisiunea), efecte);
    }

    // ---------- the reason: 1 to 500 characters after trimming ----------

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(" \t\n ")]
    public void Motivul_LipsaSauDoarSpatii_ERefuzatCu400PeCampulMotiv(string? motiv)
    {
        var eroare = Assert.Throws<EroareRegulaAfaceri>(() => ReguliModerare.VerificaMotivulRetragerii(motiv));

        Assert.Equal(400, eroare.StatusCode);
        Assert.Equal(new[] { nameof(RetragereRequest.Motiv) }, eroare.Erori!.Keys);
        Assert.Equal("Motivul retragerii este obligatoriu.", eroare.Erori[nameof(RetragereRequest.Motiv)][0]);
    }

    [Fact]
    public void Motivul_DeLa1La500DeCaractereEAceptat_PesteERefuzat()
    {
        ReguliModerare.VerificaMotivulRetragerii("a");
        ReguliModerare.VerificaMotivulRetragerii(new string('m', 500));
        ReguliModerare.VerificaMotivulRetragerii($"   {new string('m', 500)}   ");   // the bound counts after trimming

        var eroare = Assert.Throws<EroareRegulaAfaceri>(
            () => ReguliModerare.VerificaMotivulRetragerii(new string('m', 501)));

        Assert.Equal(400, eroare.StatusCode);
        Assert.Equal(new[] { nameof(RetragereRequest.Motiv) }, eroare.Erori!.Keys);
        Assert.Contains("500", eroare.Erori[nameof(RetragereRequest.Motiv)][0], StringComparison.Ordinal);
    }
}
