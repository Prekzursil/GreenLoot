using GreenLoot.Domain.Enums;

namespace GreenLoot.Application.CoordonatoriApreciati;

// Alegerea coordonatorilor apreciați din regiunea voluntarului (raport, 3.5.9), fără acces la date:
//  - apare doar un coordonator cu rangul Silvicultor sau Păzitor al pădurii. Rangul îl dă view-ul
//    v_scor_coordonator, care îl calculează din pragurile din parametru_gamificare (CR-2.2), deci aici
//    nu există praguri scrise în cod;
//  - un coordonator ține de regiunea în care are cele mai multe acțiuni validate din ultimele 90 de zile,
//    iar la egalitate de regiunea cu id-ul mai mare, ca alegerea să iasă mereu la fel;
//  - un coordonator al cărui cont nu mai e activ nu apare;
//  - se afișează primii trei după scor, descrescător; la scor egal, după id.
public static class AlegereCoordonatoriApreciati
{
    public const int ZileFereastra = 90;
    public const int MaximAfisati = 3;

    // câte acțiuni validate are un coordonator într-o regiune, în fereastra de 90 de zile
    public sealed record ActiuniPeRegiune(Guid CoordonatorId, int RegiuneId, long Numar);

    // un coordonator cu rang apreciat, cu scorul lui din view
    public sealed record Candidat(Guid CoordonatorId, long Scor);

    public static bool EsteApreciat(RangCoordonator rang) =>
        rang is RangCoordonator.SILVICULTOR or RangCoordonator.PAZITOR;

    // regiunea fiecărui coordonator (regula de sus); un coordonator fără acțiune validată lipsește din rezultat
    public static IReadOnlyDictionary<Guid, int> RegiuneaCoordonatorilor(IEnumerable<ActiuniPeRegiune> actiuni)
    {
        var celMaiBun = new Dictionary<Guid, (long Numar, int RegiuneId)>();
        foreach (var a in actiuni)
        {
            if (!celMaiBun.TryGetValue(a.CoordonatorId, out var curent)
                || a.Numar > curent.Numar
                || (a.Numar == curent.Numar && a.RegiuneId > curent.RegiuneId))
            {
                celMaiBun[a.CoordonatorId] = (a.Numar, a.RegiuneId);
            }
        }

        return celMaiBun.ToDictionary(kv => kv.Key, kv => kv.Value.RegiuneId);
    }

    // coordonatorii apreciați din regiunea dată, cu cont activ, în ordinea în care se afișează
    public static IReadOnlyList<Candidat> Alege(
        IEnumerable<Candidat> eligibili,
        IEnumerable<ActiuniPeRegiune> actiuni,
        int regiuneId,
        IReadOnlyCollection<Guid> conturiActive)
    {
        var regiuni = RegiuneaCoordonatorilor(actiuni);

        return eligibili
            .Where(c => conturiActive.Contains(c.CoordonatorId)
                        && regiuni.TryGetValue(c.CoordonatorId, out var regiune) && regiune == regiuneId)
            .OrderByDescending(c => c.Scor)
            .ThenBy(c => c.CoordonatorId)
            .Take(MaximAfisati)
            .ToList();
    }
}
