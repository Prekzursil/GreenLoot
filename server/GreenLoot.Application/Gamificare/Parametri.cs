using GreenLoot.Application.Common;
using Microsoft.EntityFrameworkCore;

namespace GreenLoot.Application.Gamificare;

// Parametrii algoritmului din 3.5.4, citiți din tabela parametru_gamificare.
// La fel din tabel vin și limitele care aveau valoare fixă în cod: numărul maxim de recunoașteri pe acțiune (6.4)
// și pragurile rangurilor coordonatorilor (3.5.9). Triggerul și view-ul le citesc din același loc,
// deci C#-ul și SQL-ul nu pot diferi (CR-2.2).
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
    int BonusFeedback = 5,
    int MaxRecunoasteriActiune = 3,
    int ActiuniMinimeScor = 2,
    int PragSilvicultor = 60,
    int PragPazitor = 80)
{
    public static async Task<Parametri> IncarcaAsync(IGreenLootDbContext db, CancellationToken ct = default)
    {
        var v = await db.ParametriGamificare.AsNoTracking().ToDictionaryAsync(p => p.Cheie, p => p.Valoare, ct);

        decimal D(string cheie) => v.TryGetValue(cheie, out var x)
            ? x
            : throw new InvalidOperationException($"Lipsește parametrul de gamificare {cheie} (tabela parametru_gamificare)");
        int I(string cheie) => (int)D(cheie);
        // cele patru limite de mai jos au fost adăugate într-o migrare ulterioară: într-o bază de date
        // care nu le are încă se folosesc valorile din raport, aceleași pe care le ia și SQL-ul atunci
        int R(string cheie, int dinRaport) => v.TryGetValue(cheie, out var x) ? (int)x : dinRaport;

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
            BonusFeedback: I("BONUS_FEEDBACK"),
            MaxRecunoasteriActiune: R("MAX_RECUNOASTERI_ACTIUNE", 3),
            ActiuniMinimeScor: R("ACTIUNI_MINIME_SCOR", 2),
            PragSilvicultor: R("PRAG_SILVICULTOR", 60),
            PragPazitor: R("PRAG_PAZITOR", 80));
    }
}
