using GreenLoot.Domain.Enums;

namespace GreenLoot.Application.Tests.Gamificare;

// Coordinator ranks (design report 3.5.9, p.11): Nou (fewer than 2 validated actions), Grădinar (SC < 60),
// Silvicultor (60 <= SC < 80), Păzitor al pădurii (SC >= 80).
//
// No pure production function computes the rank: the SQL view v_scor_coordonator (written in a migration)
// does it, and PanouCoordonatorService keeps the thresholds 60 / 80 / 2 as private constants next to a
// database query. Private logic is not exercised through reflection (task rule), so only the published
// contract of the rank names is pinned here. The thresholds themselves need MySQL: they are listed in
// fix-notes/tests.md under "For the documentation".
public class RangCoordonatorTests
{
    [Fact]
    public void EnumulAreCelePatruRanguriDinRaport_InOrdineaDeLaCelMaiMicLaCelMaiMare()
    {
        string[] asteptate = ["NOU", "GRADINAR", "SILVICULTOR", "PAZITOR"];

        Assert.Equal(asteptate, Enum.GetNames<RangCoordonator>());
        Assert.Equal(asteptate.Length, Enum.GetValues<RangCoordonator>().Length);
    }

    [Theory]
    [InlineData(RangCoordonator.NOU, "NOU")]
    [InlineData(RangCoordonator.GRADINAR, "GRADINAR")]
    [InlineData(RangCoordonator.SILVICULTOR, "SILVICULTOR")]
    [InlineData(RangCoordonator.PAZITOR, "PAZITOR")]
    public void NumeleRangului_EsteTextulSalvatDeViewulDeScorSiCelTrimisClientului(RangCoordonator rang, string text)
    {
        // v_scor_coordonator returns 'NOU', 'GRADINAR', 'SILVICULTOR' or 'PAZITOR' as text, and the view entity
        // converts it with the enum name; the API sends the same name (ScorCoordonatorDto.Rang).
        Assert.Equal(text, rang.ToString());
    }
}
