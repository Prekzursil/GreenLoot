using GreenLoot.Application.Actiuni;

namespace GreenLoot.Application.Tests.Actiuni;

// Direct publication, without moderation (audit finding R-31): a coordinator has an action created as APROBATA
// only when both hold, the permission the administrator grants explicitly (ProfilCoordonator.PoatePublicaDirect)
// and the rank "Păzitor al pădurii". The rank alone is no longer enough (a coordinator with self-registered
// volunteers reaches it). Reading the permission and the rank from the database needs MySQL; the rule is pure.
public class ReguliPublicareDirectaTests
{
    // ---------- the four cases ----------

    [Theory]
    [InlineData(true, true, true)]     // permission and rank: direct publication
    [InlineData(true, false, false)]   // permission without rank: proposal
    [InlineData(false, true, false)]   // rank without permission: proposal
    [InlineData(false, false, false)]  // neither: proposal
    public void PublicareaDirecta_CerePermisiuneaSiRangulPazitor(bool arePermisiune, bool areRangPazitor, bool publicareDirecta)
    {
        Assert.Equal(publicareDirecta, ReguliPublicareDirecta.Permite(arePermisiune, areRangPazitor));
    }
}
