using GreenLoot.Application.Gamificare;
using GreenLoot.Domain.Enums;

namespace GreenLoot.Application.Tests.Gamificare;

// Characterisation tests for the points algorithm ProceseazaParticipare (design report 3.5.4, p.8-9).
// Every expected number comes from a document:
//   - report 3.5.11, the worked example (IP2026_Raport_de_proiectare_Echipa_30.pdf, p.12),
//   - demo scenarios 8, 9 and 10 (GreenLoot-demo-scenarios-EPIC1.pdf, p.10-12),
//   - the parameter table 3.5.4 (p.8).
// Nothing here needs a database: the engine (GamificareService) reads the data and calls this function.
public class CalculXpTests
{
    private static readonly Parametri P = ParametriDocumentati.Raport354();

    // the order in which the function appends entries; the daily cap cuts from the last one backwards
    private static readonly MotivTranzactie[] OrdineCanonica =
    [
        MotivTranzactie.PARTICIPARE, MotivTranzactie.BONUS_RECUNOASTERE, MotivTranzactie.BONUS_PRIMA,
        MotivTranzactie.BONUS_EXPLORATOR, MotivTranzactie.BONUS_IMPACT
    ];

    private static RezultatCalcul Calculeaza(IntrareCalcul x) => CalculXp.Calculeaza(x, P);

    // one ordinary participation (4 h action, 4 validated hours); only the stated parts differ
    private static RezultatCalcul Participare(
        decimal ore = 4m, decimal durata = 4m, int serie = 1, bool prima = false, bool altOras = false,
        decimal kgPeParticipant = 0m, int? procentBoost = null) =>
        Calculeaza(new IntrareCalcul(ore, durata, serie, prima, altOras, kgPeParticipant, 0, procentBoost));

    private static List<(MotivTranzactie Motiv, int Xp)> Asteptat(
        params (MotivTranzactie Motiv, int Xp)[] intrari) => [.. intrari];

    private static int XpAl(RezultatCalcul r, MotivTranzactie motiv) => r.Xp.Where(x => x.Motiv == motiv).Sum(x => x.Xp);

    // ---------- Report 3.5.11: the worked example (p.12) ----------

    // The three validated participations of the example, as the engine would feed them to the function.
    private static (RezultatCalcul Octombrie, RezultatCalcul Noiembrie, RezultatCalcul Ianuarie) Exemplul35111(
        bool faraBoost = false)
    {
        var luniCuParticipare = new[] { new DateTime(2026, 10, 1), new DateTime(2026, 11, 1) };

        // October: 4 h in Bucharest (home city), plastic, 12 kg per participant, first participation
        var octombrie = Calculeaza(new IntrareCalcul(4m, 4m, 1, true, false, 12m, 0));

        // November: 5 h in Brasov, 8 kg per participant, the October boost unless the example is read without it
        var noiembrie = Calculeaza(new IntrareCalcul(5m, 5m, 2, false, true, 8m, 0, faraBoost ? null : 10));

        // January: 4 h in Bucharest, 26 kg per participant. December was absent, so the series starts over.
        var serieInIanuarie = SerieLunara.PanaLa(luniCuParticipare, new DateTime(2027, 1, 1));
        var ianuarie = Calculeaza(new IntrareCalcul(4m, 4m, serieInIanuarie, false, false, 26m, 0));

        return (octombrie, noiembrie, ianuarie);
    }

    [Fact]
    public void Raport35111_Octombrie_PrimaParticipare_Acorda100XpSi10Frunze()
    {
        // "s = 1, m = 1,0; baza 60; Primul pas +30; Impact +10" -> 100 XP (10 Frunze)
        var (r, _, _) = Exemplul35111();

        Assert.Equal(Asteptat((MotivTranzactie.PARTICIPARE, 60), (MotivTranzactie.BONUS_PRIMA, 30),
            (MotivTranzactie.BONUS_IMPACT, 10)), r.Xp);
        Assert.Equal(100, r.TotalXp);
        Assert.Equal(10, r.Frunze);
    }

    [Fact]
    public void Raport35111_Noiembrie_CuBoostDeRecunoastere_Acorda109XpInPlusFeedback5()
    {
        // "baza [70 · 1,1] = 77; boost [77 · 10%] = 7; Explorator +15; Impact +10; Feedback +5" -> 114 XP
        var (_, r, _) = Exemplul35111();

        Assert.Equal(Asteptat((MotivTranzactie.PARTICIPARE, 77), (MotivTranzactie.BONUS_RECUNOASTERE, 7),
            (MotivTranzactie.BONUS_EXPLORATOR, 15), (MotivTranzactie.BONUS_IMPACT, 10)), r.Xp);
        Assert.Equal(109, r.TotalXp);
        Assert.Equal(10, r.Frunze); // [109 / 10]

        // The second participation gets no "Primul pas" bonus again.
        Assert.Equal(0, XpAl(r, MotivTranzactie.BONUS_PRIMA));

        // The feedback bonus is a separate event (E10): GamificareService.AplicaFeedbackAsync writes its own
        // FEEDBACK transaction worth BONUS_FEEDBACK, so the example's 114 XP is 109 from the participation + 5.
        Assert.Equal(5, P.BonusFeedback);
        Assert.Equal(114, r.TotalXp + P.BonusFeedback);
    }

    [Fact]
    public void Raport35111_Ianuarie_DupaOLunaFaraParticipare_SeriaReincepeSiAcorda80Xp()
    {
        // December: "inscrisa, dar nu se prezinta -> fara XP" (E8: an absent enrollment is never awarded),
        // so the monthly series is interrupted and January is "s = 1, m = 1,0; baza 60; Impact +20" -> 80 XP.
        var luniCuParticipare = new[] { new DateTime(2026, 10, 1), new DateTime(2026, 11, 1) };
        Assert.Equal(2, SerieLunara.PanaLa(luniCuParticipare, new DateTime(2026, 11, 1)));
        Assert.Equal(0, SerieLunara.PanaLa(luniCuParticipare, new DateTime(2026, 12, 1)));
        Assert.Equal(0, SerieLunara.PanaLa(luniCuParticipare, new DateTime(2027, 1, 1)));

        var (_, _, r) = Exemplul35111();

        Assert.Equal(Asteptat((MotivTranzactie.PARTICIPARE, 60), (MotivTranzactie.BONUS_IMPACT, 20)), r.Xp);
        Assert.Equal(80, r.TotalXp);
        Assert.Equal(8, r.Frunze);
    }

    [Fact]
    public void Raport35111_TotalulDupaExemplu_Este294Xp()
    {
        // "100 XP ... 114 XP -> total 214 ... total 214 ... 80 XP -> total 294"
        var (octombrie, noiembrie, ianuarie) = Exemplul35111();

        Assert.Equal(100, octombrie.TotalXp);
        Assert.Equal(214, octombrie.TotalXp + noiembrie.TotalXp + P.BonusFeedback);
        Assert.Equal(294, octombrie.TotalXp + noiembrie.TotalXp + P.BonusFeedback + ianuarie.TotalXp);
    }

    [Fact]
    public void DouaParticipari_FaraBoostSiFeedback_Dau202Xp()
    {
        // The precondition of scenario 8 (p.10): Ana has 202 XP (level 2) after two validated participations.
        // That is the report example read without the boost and without the feedback: 100 + (77 + 15 + 10) = 202.
        var (octombrie, noiembrie, _) = Exemplul35111(faraBoost: true);

        Assert.Equal(Asteptat((MotivTranzactie.PARTICIPARE, 77), (MotivTranzactie.BONUS_EXPLORATOR, 15),
            (MotivTranzactie.BONUS_IMPACT, 10)), noiembrie.Xp);
        Assert.Equal(102, noiembrie.TotalXp);
        Assert.Equal(202, octombrie.TotalXp + noiembrie.TotalXp);
    }

    // ---------- Demo scenario 8 (p.10): Ana sees her progress ----------

    [Fact]
    public void Scenariu8_PatruOreInSibiu_Seria2_Acorda91XpSi9Sticle()
    {
        // Step 5: "seria lunara este 2 (noiembrie, decembrie), deci multiplicatorul este 1,1;
        // XP de baza = [(20 + 10 · 4) · 1,1] = 66; bonusul Explorator, pentru o actiune in alt oras
        // decat cel de resedinta = +15; bonusul Impact, pentru 12 kg pe participant (>= 8 kg) = +10; total 91 XP".
        // Ana lives in Bucharest, the action is in Sibiu; she took part before, so there is no "Primul pas".
        var r = Calculeaza(new IntrareCalcul(
            OreValidate: 4m, DurataOre: 4m, Serie: 2, PrimaParticipare: false, AltOras: true,
            KgPeParticipant: 12m, XpDejaInZi: 0));

        Assert.Equal(Asteptat((MotivTranzactie.PARTICIPARE, 66), (MotivTranzactie.BONUS_EXPLORATOR, 15),
            (MotivTranzactie.BONUS_IMPACT, 10)), r.Xp);
        Assert.Equal(91, r.TotalXp);
        Assert.Equal(9, r.Frunze); // "9 sticle noi ... (o sticla la 10 XP: [91 / 10] = 9)"
    }

    [Fact]
    public void Scenariu8_3b_PrimaParticipareValidata_PrimesteBonusulPrimulPasDe30Xp_DoarOData()
    {
        // Exception 3b (p.10): "Este prima participare validata a voluntarului: primeste bonusul
        // Primul pas (+30 XP) si insigna cu acelasi nume." (The badge itself is awarded by the engine.)
        var prima = Participare(prima: true);

        Assert.Equal(Asteptat((MotivTranzactie.PARTICIPARE, 60), (MotivTranzactie.BONUS_PRIMA, 30)), prima.Xp);
        Assert.Equal(90, prima.TotalXp);

        // ...and only once: a later participation gets the same base XP and no BONUS_PRIMA entry.
        var aDoua = Participare(prima: false);

        Assert.Equal(Asteptat((MotivTranzactie.PARTICIPARE, 60)), aDoua.Xp);
    }

    [Fact]
    public void Scenariu8_3d_Cu150XpDejaPrimitiInAceasiZi_NuSeMaiAcordaNimic()
    {
        // Exception 3d (p.10): "Voluntarul a primit deja 150 XP in aceeasi zi calendaristica:
        // plafonul zilnic se aplica, reducandu-se intai bonusurile, apoi XP-ul de baza."
        // The participation is the one of scenario 8 (91 XP); the daily cap (PLAFON_ZI, AP9) is already reached.
        Assert.Equal(150, P.PlafonZi);

        var r = Calculeaza(new IntrareCalcul(4m, 4m, 2, false, true, 12m, 150));

        Assert.Empty(r.Xp);
        Assert.Equal(0, r.TotalXp);
        Assert.Equal(0, r.Frunze); // no XP -> no bottle either
    }

    [Theory]
    // XP already received today -> what is left of the scenario 8 award (base 66, Explorator 15, Impact 10)
    [InlineData(59, 66, 15, 10)] // 59 + 91 = 150: it just fits, nothing is cut
    [InlineData(60, 66, 15, 9)]  // the last bonus (Impact) gives way first
    [InlineData(65, 66, 15, 4)]
    [InlineData(100, 50, 0, 0)]  // both bonuses are gone, then the base XP is cut
    [InlineData(140, 10, 0, 0)]
    [InlineData(149, 1, 0, 0)]
    [InlineData(150, 0, 0, 0)]
    public void Scenariu8_3d_PlafonulZilnic_ReduceIntaiBonusurileApoiXpDeBaza(
        int xpDejaInZi, int participare, int explorator, int impact)
    {
        var r = Calculeaza(new IntrareCalcul(4m, 4m, 2, false, true, 12m, xpDejaInZi));

        Assert.Equal(participare, XpAl(r, MotivTranzactie.PARTICIPARE));
        Assert.Equal(explorator, XpAl(r, MotivTranzactie.BONUS_EXPLORATOR));
        Assert.Equal(impact, XpAl(r, MotivTranzactie.BONUS_IMPACT));

        // never more than the daily cap in total, and never less than the cap allows
        Assert.True(xpDejaInZi + r.TotalXp <= P.PlafonZi);
        Assert.Equal(Math.Min(91, P.PlafonZi - xpDejaInZi), r.TotalXp);

        // an entry cut to zero disappears (also the base one, when the cap is already reached)
        var expected = new List<(MotivTranzactie Motiv, int Xp)>();
        if (participare > 0) expected.Add((MotivTranzactie.PARTICIPARE, participare));
        if (explorator > 0) expected.Add((MotivTranzactie.BONUS_EXPLORATOR, explorator));
        if (impact > 0) expected.Add((MotivTranzactie.BONUS_IMPACT, impact));
        Assert.Equal(expected, r.Xp);
    }

    [Theory]
    // The November participation of report 3.5.11 (base 77, boost 7, Explorator 15, Impact 10 = 109):
    // the cap cuts from the last bonus towards the base, and keeps the base whole while it can.
    [InlineData(30, 77, 7, 15, 10)] // 109 fits in 120: untouched
    [InlineData(60, 77, 7, 6, 0)]   // Impact to 0, Explorator to 6
    [InlineData(73, 77, 0, 0, 0)]   // every bonus to 0 (also the boost), base whole
    [InlineData(80, 70, 0, 0, 0)]   // ...and only then the base
    public void PlafonulZilnic_TaieDinUltimulBonusCatreBaza(
        int xpDejaInZi, int participare, int boost, int explorator, int impact)
    {
        var r = Calculeaza(new IntrareCalcul(5m, 5m, 2, false, true, 8m, xpDejaInZi, 10));

        var expected = Asteptat((MotivTranzactie.PARTICIPARE, participare));
        if (boost > 0) expected.Add((MotivTranzactie.BONUS_RECUNOASTERE, boost));
        if (explorator > 0) expected.Add((MotivTranzactie.BONUS_EXPLORATOR, explorator));
        if (impact > 0) expected.Add((MotivTranzactie.BONUS_IMPACT, impact));

        Assert.Equal(expected, r.Xp);
        Assert.Equal(Math.Min(109, P.PlafonZi - xpDejaInZi), r.TotalXp);
    }

    [Fact]
    public void PlafonulZilnic_PoateReduceBoostulLaZero_AtunciNuExistaTranzactieDeBoost()
    {
        // GamificareService marks a boost as used only if a BONUS_RECUNOASTERE transaction exists,
        // so a boost erased by the daily cap must not appear as a zero-valued entry
        // (the ledger also refuses valoare = 0).
        var r = Calculeaza(new IntrareCalcul(5m, 5m, 2, false, true, 8m, 73, 10));

        Assert.DoesNotContain(r.Xp, x => x.Motiv == MotivTranzactie.BONUS_RECUNOASTERE);
        Assert.All(r.Xp, x => Assert.True(x.Xp > 0));
    }

    // ---------- Demo scenario 9 (p.11): the boost at the next participation ----------

    [Fact]
    public void Scenariu9_TreiOreInBucurestiCuBoost_Acorda60XpSi6Sticle()
    {
        // Step 3: "Calculul: seria ramane 2 (aceeasi luna), XP de baza = [(20 + 10 · 3) · 1,1] = 55,
        // boost = [55 · 10%] = 5; total 60 XP, deci 6 sticle noi." Action B is in Bucharest, where Ana lives
        // (no Explorator), and it collects under 8 kg per participant (no Impact).
        var r = Calculeaza(new IntrareCalcul(
            OreValidate: 3m, DurataOre: 3m, Serie: 2, PrimaParticipare: false, AltOras: false,
            KgPeParticipant: 7m, XpDejaInZi: 0, ProcentBoost: 10));

        Assert.Equal(Asteptat((MotivTranzactie.PARTICIPARE, 55), (MotivTranzactie.BONUS_RECUNOASTERE, 5)), r.Xp);
        Assert.Equal(60, r.TotalXp);
        Assert.Equal(6, r.Frunze);
    }

    // ---------- Scenario 10 (p.12) and E10: the feedback bonus ----------

    [Fact]
    public void Scenariul10_BonusulDeFeedback_Este5Xp_InAfaraCalcululuiDeParticipare()
    {
        // "+5 XP, o singurata data pe actiune" (E10; scenario 10 step 3). The amount is the BONUS_FEEDBACK
        // parameter; "once" is enforced by AplicaFeedbackAsync and by the database (one feedback per
        // participation), both outside this function.
        Assert.Equal(5, P.BonusFeedback);

        // Awarding the feedback never adds a FEEDBACK entry to a participation.
        var participare = Scenariul9();

        Assert.DoesNotContain(participare.Xp, x => x.Motiv == MotivTranzactie.FEEDBACK);
    }

    private static RezultatCalcul Scenariul9() =>
        Calculeaza(new IntrareCalcul(3m, 3m, 2, false, false, 7m, 0, 10));

    // ---------- The formula of 3.5.4: base XP, hours, series, boost and bonuses ----------

    [Theory]
    [InlineData(0.5, 4, 25)]   // 20 + 10 · 0,5
    [InlineData(2.5, 4, 45)]   // 20 + 10 · 2,5 (hours are stored with one decimal)
    [InlineData(4, 4, 60)]
    [InlineData(4, 3, 50)]     // more validated hours than the action lasts: capped at the duration
    [InlineData(5.7, 6, 77)]   // Ana's second seeded participation (5.7 of 6 hours, series 1) -> 77 + 15 + 10 = 102, with the first 100 = 202
    [InlineData(6, 8, 80)]    // ORE_MAX = 6
    [InlineData(6.5, 8, 80)]
    [InlineData(8, 8, 80)]
    public void XpDeBaza_Este20Plus10PeOra_MaximDurataSiMaxim6Ore(double ore, double durata, int baza)
    {
        // "ORE_MAX 10 / 6: XP pentru fiecare ora validata, cel mult 6 ore pe actiune"
        var r = Calculeaza(new IntrareCalcul((decimal)ore, (decimal)durata, 1, false, false, 0m, 0));

        Assert.Equal(Asteptat((MotivTranzactie.PARTICIPARE, baza)), r.Xp);
    }

    [Theory]
    [InlineData(0, 60)]  // no month in the series counts like the first one
    [InlineData(1, 60)]  // m = 1,0
    [InlineData(2, 66)]  // m = 1,1 (scenarios 8 and 9)
    [InlineData(3, 72)]  // m = 1,2
    [InlineData(4, 78)]  // m = 1,3
    [InlineData(5, 84)]  // m = 1,4
    [InlineData(6, 90)]  // m = 1,5: MULT_MAX is reached
    [InlineData(7, 90)]  // the multiplier stays at 1,5
    [InlineData(12, 90)]
    public void MultiplicatorulSeriei_Cu01PeLunaDeSerie_Maxim15(int serie, int baza)
    {
        // "PAS_SERIE 0,1 / MULT_MAX 1,5: multiplicatorul seriei: m = min(1 + 0,1 (s - 1); 1,5), aplicat doar XP-ului de baza"
        var r = Calculeaza(new IntrareCalcul(4m, 4m, serie, false, false, 0m, 0));

        Assert.Equal(Asteptat((MotivTranzactie.PARTICIPARE, baza)), r.Xp);
    }

    [Theory]
    [InlineData(3, 2, 55, 5)]   // scenario 9: [55 · 10%] = 5
    [InlineData(4, 2, 66, 6)]   // [66 · 10%] = 6
    [InlineData(5, 2, 77, 7)]   // report 3.5.11: [77 · 10%] = 7
    [InlineData(5, 1, 70, 7)]
    public void BoostulDeRecunoastere_EsteUnProcentDinXpDeBaza_RotunjitInJos(
        double ore, int serie, int baza, int boost)
    {
        // "BOOST_RECUNOASTERE 10% / 30 de zile: procentul aplicat XP-ului de baza la urmatoarea participare
        // validata, dupa o recunoastere" - the floor matters: 55 · 10% is 5,5 and 5 XP are given.
        var r = Calculeaza(new IntrareCalcul((decimal)ore, (decimal)ore, serie, false, false, 0m, 0, 10));

        Assert.Equal(Asteptat((MotivTranzactie.PARTICIPARE, baza), (MotivTranzactie.BONUS_RECUNOASTERE, boost)), r.Xp);
    }

    [Fact]
    public void Boostul_NuSeAplicaBonusurilor()
    {
        // Only the base is boosted: 10% of 60 is 6; the other bonuses keep their value.
        var r = Calculeaza(new IntrareCalcul(4m, 4m, 1, true, true, 12m, 0, 10));

        Assert.Equal(Asteptat((MotivTranzactie.PARTICIPARE, 60), (MotivTranzactie.BONUS_RECUNOASTERE, 6),
            (MotivTranzactie.BONUS_PRIMA, 30), (MotivTranzactie.BONUS_EXPLORATOR, 15),
            (MotivTranzactie.BONUS_IMPACT, 10)), r.Xp);
        Assert.Equal(121, r.TotalXp);
    }

    [Fact]
    public void Boostul_SeRotunjesteInJosChiarDacaProcentulNuEste10()
    {
        // 15% of 66 is 9,9 -> 9 XP.
        var r = Calculeaza(new IntrareCalcul(4m, 4m, 2, false, false, 0m, 0, 15));

        Assert.Equal(Asteptat((MotivTranzactie.PARTICIPARE, 66), (MotivTranzactie.BONUS_RECUNOASTERE, 9)), r.Xp);
    }

    [Theory]
    [InlineData(null, 60)]
    [InlineData(0, 60)]
    [InlineData(-5, 60)]
    [InlineData(1, 30)] // 1% of 30 is 0,3: nothing to give, so no entry
    public void FaraBoostUtil_NuExistaIntrareDeBoost(int? procentBoost, int baza)
    {
        // "daca b = null ... - (nefolosit, nerevocat, neexpirat) - nu se acorda boost"
        var ore = procentBoost == 1 ? 1m : 4m;
        var r = Calculeaza(new IntrareCalcul(ore, ore, 1, false, false, 0m, 0, procentBoost));

        Assert.Equal(Asteptat((MotivTranzactie.PARTICIPARE, baza)), r.Xp);
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(7.99, 0)]   // under 8 kg: no bonus
    [InlineData(8, 10)]     // KG_IMPACT_MIC: ">= 8 kg"
    [InlineData(12, 10)]    // scenario 8
    [InlineData(14.99, 10)]
    [InlineData(15, 20)]    // KG_IMPACT_MARE: ">= 15 kg"
    [InlineData(59.99, 20)]
    [InlineData(60, 20)]    // exactly 60 kg is not "over 60": the bonus is still given
    [InlineData(60.01, 0)]  // KG_SUSPECT: "peste 60 kg: pe participant nu se acordă bonus (R3)"
    [InlineData(100, 0)]
    public void BonusulDeImpact_UrmeazaPragurileDeKgPeParticipant(double kg, int impact)
    {
        // "BONUS_IMPACT 10 / 20: cantitate medie pe participant >= 8 kg / >= 15 kg (pese 60 kg: semnalare R3, fara bonus)"
        var r = Calculeaza(new IntrareCalcul(4m, 4m, 1, false, false, (decimal)kg, 0));

        Assert.Equal(impact, XpAl(r, MotivTranzactie.BONUS_IMPACT));
        Assert.Equal(60 + impact, r.TotalXp);
    }

    [Theory]
    [InlineData(true, 15)]
    [InlineData(false, 0)]
    public void BonusulExplorator_DoarPentruUnActiuneInAltOrasDecatCelDeResedinta(bool altOras, int explorator)
    {
        // "BONUS_EXPLORATOR 15: actiune intr-un alt oras decat cel de resedinta"
        var r = Participare(altOras: altOras);

        Assert.Equal(explorator, XpAl(r, MotivTranzactie.BONUS_EXPLORATOR));
        Assert.Equal(60 + explorator, r.TotalXp);
    }

    [Theory]
    [InlineData(0, 91, 9)]    // scenario 8: [91 / 10] = 9 bottles
    [InlineData(65, 85, 8)]   // cut to 85 XP by the daily cap -> 8 bottles
    [InlineData(140, 10, 1)]
    [InlineData(150, 0, 0)]
    public void Frunzele_VinDinXpAcordat_ImpartitLa10_RotunjitInJos(int xpDejaInZi, int xpAcordat, int frunze)
    {
        // "RATA_FRUNZE 1 / 10: Frunze = [XP acordat / 10]" - from the XP actually awarded, after the daily cap.
        var r = Calculeaza(new IntrareCalcul(4m, 4m, 2, false, true, 12m, xpDejaInZi));

        Assert.Equal(xpAcordat, r.TotalXp);
        Assert.Equal(frunze, r.Frunze);
    }

    // ---------- Invariants that hold for any input ----------

    [Fact]
    public void OricareArFiIntrarea_TranzactiileSuntCorecte_SiPlafonulZilnicNuSeDepaseste()
    {
        decimal[] ore = [1m, 2.5m, 4m, 6m, 8m];
        int[] serii = [0, 1, 2, 3, 7];
        bool[] daNu = [false, true];
        decimal[] kg = [0m, 8m, 15m, 60m, 61m];
        int?[] boosturi = [null, 10];
        int[] dejaAzi = [0, 59, 100, 149, 150];

        foreach (var o in ore)
        foreach (var serie in serii)
        foreach (var prima in daNu)
        foreach (var altOras in daNu)
        foreach (var k in kg)
        foreach (var boost in boosturi)
        foreach (var deja in dejaAzi)
        {
            var r = Calculeaza(new IntrareCalcul(o, 8m, serie, prima, altOras, k, deja, boost));
            var descriere = $"ore={o} serie={serie} prima={prima} altOras={altOras} kg={k} boost={boost} deja={deja}";

            // the check constraint of the ledger refuses 0, and the cap can reduce an entry to 0: none survives
            Assert.All(r.Xp, x => Assert.True(x.Xp > 0, descriere));

            // each motive appears at most once, in the canonical order (the service relies on this order
            // when it looks for the boost transaction, and the cap relies on it when it cuts)
            var pozitii = r.Xp.Select(x => Array.IndexOf(OrdineCanonica, x.Motiv)).ToList();
            Assert.All(pozitii, p => Assert.True(p >= 0, descriere));
            Assert.Equal(pozitii.Count, pozitii.Distinct().Count());
            Assert.True(pozitii.SequenceEqual(pozitii.OrderBy(p => p)), descriere);

            // the daily cap is the only thing that changes an award
            var integral = Calculeaza(new IntrareCalcul(o, 8m, serie, prima, altOras, k, 0, boost));
            Assert.Equal(Math.Min(integral.TotalXp, P.PlafonZi - deja), r.TotalXp);
            Assert.True(deja + r.TotalXp <= P.PlafonZi, descriere);

            Assert.Equal(r.Xp.Sum(x => x.Xp), r.TotalXp);
            Assert.Equal(r.TotalXp / P.RataFrunze, r.Frunze);
        }
    }
}
