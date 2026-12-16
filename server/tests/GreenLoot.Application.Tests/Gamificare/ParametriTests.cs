using GreenLoot.Application.Gamificare;

namespace GreenLoot.Application.Tests.Gamificare;

// The record the points engine reads its parameters into (design report 3.5.4, p.8).
// Loading it needs the database (Parametri.IncarcaAsync), so only what holds without one is pinned here.
public class ParametriTests
{
    [Fact]
    public void ParametriiAdaugatiInSprint3_AuValorileDocumentateCaValoriImplicite()
    {
        // The last parameters of the record are optional. Their defaults are the documented values:
        // the recognition boost of 10% valid for 30 days (3.5.4) and the feedback bonus of 5 XP (E10, scenario 10).
        var p = new Parametri(0m, 0m, 0m, 0m, 0m, 0, 0, 0, 0, 0m, 0m, 0m, 0, 0, 0);

        Assert.Equal(10, p.BoostProcent);
        Assert.Equal(30, p.BoostZile);
        Assert.Equal(5, p.BonusFeedback);
    }

    [Fact]
    public void PragurileRangurilorCoordonatorilor_SiLimitaDeRecunoasteri_AuValorileDinRaportCaValoriImplicite()
    {
        // The rank is computed from parameters read out of parametru_gamificare (3.5.9), and the view
        // v_scor_coordonator uses the same defaults when a row is missing (migration Audit_LimiteSiReguli):
        // Silvicultor from 60, Păzitor from 80, "Nou" and the neutral score under 2 validated actions;
        // at most 3 recognitions per action (CF-C12).
        var p = new Parametri(0m, 0m, 0m, 0m, 0m, 0, 0, 0, 0, 0m, 0m, 0m, 0, 0, 0);

        Assert.Equal(3, p.MaxRecunoasteriActiune);
        Assert.Equal(2, p.ActiuniMinimeScor);
        Assert.Equal(60, p.PragSilvicultor);
        Assert.Equal(80, p.PragPazitor);
    }
}
