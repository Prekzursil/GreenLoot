using GreenLoot.Domain.Enums;

namespace GreenLoot.Application.Gamificare;

// Datele de care are nevoie calculul pentru o participare validată
public sealed record IntrareCalcul(
    decimal OreValidate,
    decimal DurataOre,
    int Serie,                 // luni consecutive cu participare, inclusiv luna acțiunii
    bool PrimaParticipare,
    bool AltOras,              // acțiunea e în alt oraș decât cel de reședință
    decimal KgPeParticipant,
    int XpDejaInZi,            // XP primit deja pentru alte acțiuni din aceeași zi
    int? ProcentBoost = null); // boost-ul de recunoaștere disponibil (CelMaiVechiBoostDisponibil), dacă există

public sealed record RezultatCalcul(IReadOnlyList<(MotivTranzactie Motiv, int Xp)> Xp, int Frunze)
{
    public int TotalXp => Xp.Sum(t => t.Xp);
}

// Funcția ProceseazaParticipare din raport (3.5.4).
// Funcție pură (fără bază de date), ca să poată fi verificată pe exemplul din 3.5.11.
// Nu sunt incluse încă: Echipele Verzi și fotografiile (EPIC 2).
public static class CalculXp
{
    public static RezultatCalcul Calculeaza(IntrareCalcul x, Parametri p)
    {
        var ore = Math.Min(Math.Min(x.OreValidate, x.DurataOre), p.OreMax);
        var multiplicator = Math.Min(1 + p.PasSerie * (Math.Max(x.Serie, 1) - 1), p.MultMax);
        var baza = (int)Math.Floor((p.XpBaza + p.XpOra * ore) * multiplicator);

        var t = new List<(MotivTranzactie Motiv, int Xp)> { (MotivTranzactie.PARTICIPARE, baza) };

        // boost-ul se aplică doar XP-ului de bază (3.5.4): ⌊baza · procent / 100⌋
        if (x.ProcentBoost is > 0)
        {
            var boost = baza * x.ProcentBoost.Value / 100;
            if (boost > 0)
            {
                t.Add((MotivTranzactie.BONUS_RECUNOASTERE, boost));
            }
        }

        if (x.PrimaParticipare)
        {
            t.Add((MotivTranzactie.BONUS_PRIMA, p.BonusPrima));
        }

        if (x.AltOras)
        {
            t.Add((MotivTranzactie.BONUS_EXPLORATOR, p.BonusExplorator));
        }

        // peste KG_SUSPECT nu se acordă bonus (în raport: semnalare R3, care vine cu antifrauda)
        if (x.KgPeParticipant <= p.KgSuspect)
        {
            if (x.KgPeParticipant >= p.KgImpactMare)
            {
                t.Add((MotivTranzactie.BONUS_IMPACT, p.BonusImpactMare));
            }
            else if (x.KgPeParticipant >= p.KgImpactMic)
            {
                t.Add((MotivTranzactie.BONUS_IMPACT, p.BonusImpactMic));
            }
        }

        var rest = Math.Max(p.PlafonZi - x.XpDejaInZi, 0);
        t = Trunchiaza(t, rest);

        var frunze = t.Sum(e => e.Xp) / p.RataFrunze;
        return new RezultatCalcul(t, frunze);
    }

    // plafonul zilnic: se reduc întâi bonusurile (de la ultimul), apoi participarea
    private static List<(MotivTranzactie Motiv, int Xp)> Trunchiaza(List<(MotivTranzactie Motiv, int Xp)> t, int rest)
    {
        var surplus = t.Sum(e => e.Xp) - rest;
        for (var i = t.Count - 1; i >= 0 && surplus > 0; i--)
        {
            var scazut = Math.Min(surplus, t[i].Xp);
            t[i] = (t[i].Motiv, t[i].Xp - scazut);
            surplus -= scazut;
        }

        return t.Where(e => e.Xp > 0).ToList();
    }
}
