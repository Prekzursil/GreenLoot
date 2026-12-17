using GreenLoot.Application.CoordonatoriApreciati;
using GreenLoot.Domain.Enums;

namespace GreenLoot.Application.Tests.CoordonatoriApreciati;

// The choice behind "Coordonatori apreciați în regiunea ta" (design report 3.5.9, page W02): who is
// appreciated (rank Silvicultor or Păzitor al pădurii, as the view v_scor_coordonator computes it), the region
// a coordinator belongs to (where they had the most validated actions in the last 90 days, ties to the higher
// region id) and the order (by score, then by id, at most three). The queries need MySQL; the rules are pure.
public class AlegereCoordonatoriApreciatiTests
{
    // ids that order 1, 2, 3 ... whatever the order in which they are listed
    private static Guid Id(int n) => Guid.Parse($"00000000-0000-0000-0000-{n:D12}");

    private static AlegereCoordonatoriApreciati.Candidat Candidat(int coordonator, long scor) => new(Id(coordonator), scor);

    private static AlegereCoordonatoriApreciati.ActiuniPeRegiune Actiuni(int coordonator, int regiune, long numar) =>
        new(Id(coordonator), regiune, numar);

    private static Guid[] Toti(params int[] coordonatori) => [.. coordonatori.Select(Id)];

    // ---------- who is appreciated ----------

    [Theory]
    [InlineData(RangCoordonator.NOU, false)]
    [InlineData(RangCoordonator.GRADINAR, false)]
    [InlineData(RangCoordonator.SILVICULTOR, true)]
    [InlineData(RangCoordonator.PAZITOR, true)]
    public void ApareDoarCoordonatorulCuRangulSilvicultorSauPazitorulPadurii(RangCoordonator rang, bool apreciat)
    {
        Assert.Equal(apreciat, AlegereCoordonatoriApreciati.EsteApreciat(rang));
    }

    [Fact]
    public void Fereastra_EsteDe90DeZile_IarSectiuneaArataCelMultTreiCoordonatori()
    {
        Assert.Equal(90, AlegereCoordonatoriApreciati.ZileFereastra);
        Assert.Equal(3, AlegereCoordonatoriApreciati.MaximAfisati);
    }

    // ---------- the region of a coordinator ----------

    [Fact]
    public void RegiuneaCoordonatorului_EsteCeaCuCeleMaiMulteActiuniValidate()
    {
        AlegereCoordonatoriApreciati.ActiuniPeRegiune[] actiuni = [Actiuni(1, 1, 2), Actiuni(1, 3, 5), Actiuni(1, 4, 1), Actiuni(2, 2, 7)];

        var regiuni = AlegereCoordonatoriApreciati.RegiuneaCoordonatorilor(actiuni);

        Assert.Equal(3, regiuni[Id(1)]);
        Assert.Equal(2, regiuni[Id(2)]);
    }

    [Fact]
    public void LaEgalitate_IntreDouaRegiuni_CastigaRegiuneaCuIdulMaiMare_IndiferentDeOrdineaRandurilor()
    {
        AlegereCoordonatoriApreciati.ActiuniPeRegiune[] actiuni = [Actiuni(1, 1, 3), Actiuni(1, 3, 3)];

        var regiuni = AlegereCoordonatoriApreciati.RegiuneaCoordonatorilor(actiuni);
        var invers = AlegereCoordonatoriApreciati.RegiuneaCoordonatorilor(actiuni.Reverse());

        Assert.Equal(3, regiuni[Id(1)]);
        Assert.Equal(3, invers[Id(1)]);
    }

    [Fact]
    public void CoordonatorulFaraActiuniValidate_NuAreNicioRegiune()
    {
        var regiuni = AlegereCoordonatoriApreciati.RegiuneaCoordonatorilor([Actiuni(1, 1, 4)]);

        Assert.Equal([Id(1)], regiuni.Keys);
    }

    // ---------- the choice ----------

    [Fact]
    public void Alegerea_TineDoarCoordonatoriiDinRegiuneaMea_SiDoarPeCeiCuContulActiv()
    {
        // 1: in my region; 2: in another region; 3: in my region, but the account is no longer active
        AlegereCoordonatoriApreciati.ActiuniPeRegiune[] actiuni = [Actiuni(1, 1, 2), Actiuni(2, 2, 9), Actiuni(3, 1, 4)];

        var alesi = AlegereCoordonatoriApreciati.Alege(
            [Candidat(2, 95), Candidat(3, 90), Candidat(1, 70)], actiuni, regiuneId: 1, Toti(1, 2));

        Assert.Equal([Id(1)], alesi.Select(a => a.CoordonatorId));
    }

    [Fact]
    public void Alegerea_OrdoneazaDupaScorDescrescator_LaScorEgalDupaId_SiTineDoarPrimiiTrei()
    {
        AlegereCoordonatoriApreciati.ActiuniPeRegiune[] actiuni =
            [Actiuni(1, 1, 1), Actiuni(2, 1, 1), Actiuni(3, 1, 1), Actiuni(4, 1, 1), Actiuni(5, 1, 1)];

        // the input is neither by score nor by id; 4 and 2 share the score 85
        var alesi = AlegereCoordonatoriApreciati.Alege(
            [Candidat(3, 92), Candidat(4, 85), Candidat(1, 61), Candidat(2, 85), Candidat(5, 80)],
            actiuni, regiuneId: 1, Toti(1, 2, 3, 4, 5));

        Assert.Equal([Id(3), Id(2), Id(4)], alesi.Select(a => a.CoordonatorId));
        Assert.Equal([92, 85, 85], alesi.Select(a => a.Scor));
    }

    [Fact]
    public void Alegerea_EGoala_CandRegiuneaMeaNuAreNimeni_SauCandNimeniNuECuContActiv()
    {
        AlegereCoordonatoriApreciati.ActiuniPeRegiune[] actiuni = [Actiuni(1, 2, 1)];

        Assert.Empty(AlegereCoordonatoriApreciati.Alege([Candidat(1, 90)], actiuni, regiuneId: 1, Toti(1)));
        Assert.Empty(AlegereCoordonatoriApreciati.Alege([Candidat(1, 90)], actiuni, regiuneId: 2, []));
        Assert.Empty(AlegereCoordonatoriApreciati.Alege([], actiuni, regiuneId: 2, [Id(1)]));
    }
}
