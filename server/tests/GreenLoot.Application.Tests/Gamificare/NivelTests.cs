using GreenLoot.Application.Gamificare;
using GreenLoot.Application.Tests.Persistence;
using GreenLoot.Domain.Entities;

namespace GreenLoot.Application.Tests.Gamificare;

// Levels (design report 3.5.5, p.9): the volunteer's level is the highest level whose XP minimum is not
// above the total XP. The level is never stored; it is computed from the points ledger.
//
// No pure production function exists for this lookup: ProgresService.ProgresAsync does it inline, between
// its database queries (recorded under "Defects found in production code" in fix-notes/tests.md).
// So this class pins the two things that can be checked without a database:
//   1. the nivel rows the database is seeded with, read from the EF model (no connection),
//   2. that the documented XP totals give the documented levels under the documented rule.
// The rule is restated in NivelPentruXp below; it is not the service's code.
public class NivelTests
{
    // the rule of 3.5.5, applied to an in-memory nivel table
    private static Nivel? NivelPentruXp(IEnumerable<Nivel> niveluri, int xp) =>
        niveluri.OrderBy(n => n.XpMinim).LastOrDefault(n => n.XpMinim <= xp);

    // scenario 8, step 5 (demo scenarios p.10): 4 h in Sibiu, series 2, 12 kg per participant -> 91 XP
    private static RezultatCalcul Scenariul8() => CalculXp.Calculeaza(
        new IntrareCalcul(OreValidate: 4m, DurataOre: 4m, Serie: 2, PrimaParticipare: false, AltOras: true,
            KgPeParticipant: 12m, XpDejaInZi: 0),
        ParametriDocumentati.Raport354());

    // scenario 9, step 3 (p.11): 3 h in Bucharest with the 10% boost -> 60 XP
    private static RezultatCalcul Scenariul9() => CalculXp.Calculeaza(
        new IntrareCalcul(OreValidate: 3m, DurataOre: 3m, Serie: 2, PrimaParticipare: false, AltOras: false,
            KgPeParticipant: 7m, XpDejaInZi: 0, ProcentBoost: 10),
        ParametriDocumentati.Raport354());

    [Fact]
    public void TabelulNivel_EsteInsamantatCuPragurileSiNumeleDinRaportul355()
    {
        // Nivel | Nume (etapa copacului) | XP minim
        (int Id, string Nume, int XpMinim)[] asteptat =
        [
            (1, "Sămânță", 0), (2, "Răsad", 150), (3, "Puiet", 300), (4, "Copac tânăr", 500), (5, "Copac falnic", 1000)
        ];

        var praguri = ModelulEf.Seed<Nivel>()
            .OrderBy(n => n.Id)
            .Select(n => (Id: (int)n.Id, n.Nume, n.XpMinim))
            .ToArray();

        Assert.Equal(asteptat, praguri);
    }

    [Theory]
    [InlineData(0, 1, "Sămânță")]
    [InlineData(100, 1, "Sămânță")]    // report 3.5.11, October: "nivel 1, 67% spre Răsad"
    [InlineData(149, 1, "Sămânță")]
    [InlineData(150, 2, "Răsad")]      // XP_minim(nivel) belongs to the level
    [InlineData(202, 2, "Răsad")]      // scenario 8 precondition (p.10): "202 XP (nivelul 2)"
    [InlineData(214, 2, "Răsad")]      // report 3.5.11, November: "total 214; nivelul 2 (Răsad)"
    [InlineData(293, 2, "Răsad")]      // after scenario 8: 202 + 91
    [InlineData(294, 2, "Răsad")]      // report 3.5.11, January: "total 294"
    [InlineData(299, 2, "Răsad")]
    [InlineData(300, 3, "Puiet")]
    [InlineData(353, 3, "Puiet")]      // scenario 9 (p.11): "Cu 353 XP Ana trece de pragul de 300"
    [InlineData(499, 3, "Puiet")]
    [InlineData(500, 4, "Copac tânăr")]
    [InlineData(999, 4, "Copac tânăr")]
    [InlineData(1000, 5, "Copac falnic")]
    [InlineData(5000, 5, "Copac falnic")] // there is no level above the last one
    public void Nivelul_EsteCelMaiInaltNivelAlCaruiPragNuDepasesteXpTotal(int xp, int idNivel, string numeNivel)
    {
        var nivel = NivelPentruXp(ModelulEf.Seed<Nivel>(), xp);

        Assert.NotNull(nivel);
        Assert.Equal(idNivel, (int)nivel!.Id);
        Assert.Equal(numeNivel, nivel.Nume);
    }

    [Fact]
    public void Scenariile8Si9_DucNivelulLuiAnaDeLa202XpNivelul2La353XpNivelul3()
    {
        // Scenario 8: "Ana are 91 XP in plus" on the 202 XP she starts with -> 293, still level 2.
        // Scenario 9: 293 + 60 = 353 -> "trece de pragul de 300 ... si arata nivelul 3".
        const int xpInainteDeDemo = 202;
        var niveluri = ModelulEf.Seed<Nivel>();

        var dupaScenariul8 = xpInainteDeDemo + Scenariul8().TotalXp;
        var dupaScenariul9 = dupaScenariul8 + Scenariul9().TotalXp;

        Assert.Equal(293, dupaScenariul8);
        Assert.Equal(353, dupaScenariul9);
        Assert.Equal("Răsad", NivelPentruXp(niveluri, dupaScenariul8)!.Nume);
        Assert.Equal("Puiet", NivelPentruXp(niveluri, dupaScenariul9)!.Nume);
    }
}
