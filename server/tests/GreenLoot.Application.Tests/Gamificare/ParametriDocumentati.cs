using GreenLoot.Application.Gamificare;

namespace GreenLoot.Application.Tests.Gamificare;

/// <summary>
/// The initial parameters of the points algorithm, exactly as in the design report (3.5.4, p.8).
/// These are the values the <c>parametru_gamificare</c> table is seeded with; the model tests
/// assert that the seed still matches, so a drift between the documents and the database is caught.
/// </summary>
internal static class ParametriDocumentati
{
    public const string XpBaza = "XP_BAZA";
    public const string XpOra = "XP_ORA";
    public const string OreMax = "ORE_MAX";
    public const string PasSerie = "PAS_SERIE";
    public const string MultMax = "MULT_MAX";
    public const string BonusPrima = "BONUS_PRIMA";
    public const string BonusExplorator = "BONUS_EXPLORATOR";
    public const string BonusImpactMic = "BONUS_IMPACT_MIC";
    public const string BonusImpactMare = "BONUS_IMPACT_MARE";
    public const string KgImpactMic = "KG_IMPACT_MIC";
    public const string KgImpactMare = "KG_IMPACT_MARE";
    public const string KgSuspect = "KG_SUSPECT";
    public const string PlafonZi = "PLAFON_ZI";
    public const string RataFrunze = "RATA_FRUNZE";
    public const string CapacitateContainer = "CAPACITATE_CONTAINER";
    public const string BoostProcent = "BOOST_PROCENT";
    public const string BoostZile = "BOOST_ZILE";
    public const string BonusFeedback = "BONUS_FEEDBACK";

    /// <summary>Parameter key (the <c>cheie</c> column) and its documented value.</summary>
    public static IReadOnlyDictionary<string, decimal> Valori { get; } =
        new Dictionary<string, decimal>
        {
            [XpBaza] = 20m,
            [XpOra] = 10m,
            [OreMax] = 6m,
            [PasSerie] = 0.1m,
            [MultMax] = 1.5m,
            [BonusPrima] = 30m,
            [BonusExplorator] = 15m,
            [BonusImpactMic] = 10m,
            [BonusImpactMare] = 20m,
            [KgImpactMic] = 8m,
            [KgImpactMare] = 15m,
            [KgSuspect] = 60m,
            [PlafonZi] = 150m,
            [RataFrunze] = 10m,
            [CapacitateContainer] = 100m,
            [BoostProcent] = 10m,
            [BoostZile] = 30m,
            [BonusFeedback] = 5m
        };

    private static int Int(string cheie) => (int)Valori[cheie];

    /// <summary>The same parameters as the record <c>Parametri.IncarcaAsync</c> builds from the table.</summary>
    public static Parametri Raport354() => new(
        XpBaza: Valori[XpBaza],
        XpOra: Valori[XpOra],
        OreMax: Valori[OreMax],
        PasSerie: Valori[PasSerie],
        MultMax: Valori[MultMax],
        BonusPrima: Int(BonusPrima),
        BonusExplorator: Int(BonusExplorator),
        BonusImpactMic: Int(BonusImpactMic),
        BonusImpactMare: Int(BonusImpactMare),
        KgImpactMic: Valori[KgImpactMic],
        KgImpactMare: Valori[KgImpactMare],
        KgSuspect: Valori[KgSuspect],
        PlafonZi: Int(PlafonZi),
        RataFrunze: Int(RataFrunze),
        CapacitateContainer: Int(CapacitateContainer),
        BoostProcent: Int(BoostProcent),
        BoostZile: Int(BoostZile),
        BonusFeedback: Int(BonusFeedback));
}
