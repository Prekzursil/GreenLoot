using GreenLoot.Application.Common;
using Microsoft.EntityFrameworkCore;

namespace GreenLoot.Application.Gamificare;

// Parametrii algoritmului din 3.5.4, citiți din tabela parametru_gamificare.
public sealed record Parametri(
    decimal XpBaza,
    decimal XpOra,
    decimal OreMax,
    decimal PasSerie,
    decimal MultMax,
    int BonusPrima,
    int BonusExplorator,
    int BonusImpactMic,
    int BonusImpactMare,
    decimal KgImpactMic,
    decimal KgImpactMare,
    decimal KgSuspect,
    int PlafonZi,
    int RataFrunze,
    int CapacitateContainer,
    int BoostProcent = 10,
    int BoostZile = 30,
    int BonusFeedback = 5)
{
    public static async Task<Parametri> IncarcaAsync(IGreenLootDbContext db, CancellationToken ct = default)
    {
        var v = await db.ParametriGamificare.AsNoTracking().ToDictionaryAsync(p => p.Cheie, p => p.Valoare, ct);

        decimal D(string cheie) => v.TryGetValue(cheie, out var x)
            ? x
            : throw new InvalidOperationException($"Lipsește parametrul de gamificare {cheie} (tabela parametru_gamificare)");
        int I(string cheie) => (int)D(cheie);

        return new Parametri(
            XpBaza: D("XP_BAZA"),
            XpOra: D("XP_ORA"),
            OreMax: D("ORE_MAX"),
            PasSerie: D("PAS_SERIE"),
            MultMax: D("MULT_MAX"),
            BonusPrima: I("BONUS_PRIMA"),
            BonusExplorator: I("BONUS_EXPLORATOR"),
            BonusImpactMic: I("BONUS_IMPACT_MIC"),
            BonusImpactMare: I("BONUS_IMPACT_MARE"),
            KgImpactMic: D("KG_IMPACT_MIC"),
            KgImpactMare: D("KG_IMPACT_MARE"),
            KgSuspect: D("KG_SUSPECT"),
            PlafonZi: I("PLAFON_ZI"),
            RataFrunze: I("RATA_FRUNZE"),
            CapacitateContainer: I("CAPACITATE_CONTAINER"),
            BoostProcent: I("BOOST_PROCENT"),
            BoostZile: I("BOOST_ZILE"),
            BonusFeedback: I("BONUS_FEEDBACK"));
    }
}
