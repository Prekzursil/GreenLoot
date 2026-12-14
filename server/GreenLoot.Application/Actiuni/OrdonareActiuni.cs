namespace GreenLoot.Application.Actiuni;

// ordonarea listei de acțiuni (raport, 3.5.9)
public static class OrdonareActiuni
{
    public const string Relevanta = "relevanta";
    public const string Data = "data";
    public const string Apropiere = "apropiere";
    public const string Scor = "scor";

    public static readonly IReadOnlySet<string> Toate = new HashSet<string> { Relevanta, Data, Apropiere, Scor };

    // coordonatorii „Nou” și cei fără scor intră la ordonare cu scorul neutru 50
    public const int ScorNeutru = 50;

    private const double DistantaMaximaKm = 50;
    private const double ZileMaxime = 30;
    private const double RazaPamantuluiKm = 6371;

    public record Candidat(Guid Id, DateTime Inceput, decimal Lat, decimal Lng, Guid CoordonatorId);

    public static IEnumerable<Guid> Ordoneaza(
        IEnumerable<Candidat> candidati,
        string ordonare,
        (double Lat, double Lng)? origine,
        IReadOnlyDictionary<Guid, long> scoruri,
        DateTime acum)
    {
        // momentul de referință rotunjit la oră și relevanța la 6 zecimale: paginile cerute una după alta
        // păstrează aceeași ordine, iar acțiunile cu aceeași relevanță se departajează stabil
        var referinta = new DateTime(acum.Year, acum.Month, acum.Day, acum.Hour, 0, 0, DateTimeKind.Utc);
        double ScorDe(Candidat c) => scoruri.TryGetValue(c.CoordonatorId, out var s) ? s : ScorNeutru;
        double? DistantaDe(Candidat c) => origine is { } o ? DistantaKm(o.Lat, o.Lng, (double)c.Lat, (double)c.Lng) : null;

        var ordonate = ordonare switch
        {
            Scor => candidati.OrderByDescending(ScorDe),
            Apropiere when origine is not null => candidati.OrderBy(c => DistantaDe(c) ?? double.MaxValue),
            Relevanta => candidati.OrderByDescending(c =>
                Math.Round(CalculeazaRelevanta(DistantaDe(c), (c.Inceput - referinta).TotalDays, ScorDe(c)), 6)),
            _ => candidati.OrderBy(c => c.Inceput)
        };

        // la egalitate: data, apoi id-ul, ca paginile să rămână stabile
        return ordonate.ThenBy(c => c.Inceput).ThenBy(c => c.Id).Select(c => c.Id);
    }

    // relevanță = 0,5·Apr + 0,3·Dată + 0,2·SC/100; fără locația utilizatorului, Apr = 0
    public static double CalculeazaRelevanta(double? distantaKm, double zilePanaLaActiune, double scor)
    {
        var apropiere = distantaKm is double d ? 1 - Math.Min(d / DistantaMaximaKm, 1) : 0;
        var data = 1 - Math.Min(Math.Max(zilePanaLaActiune, 0) / ZileMaxime, 1);
        return 0.5 * apropiere + 0.3 * data + 0.2 * scor / 100;
    }

    public static double DistantaKm(double lat1, double lng1, double lat2, double lng2)
    {
        static double Radiani(double grade) => grade * Math.PI / 180;
        var dLat = Radiani(lat2 - lat1);
        var dLng = Radiani(lng2 - lng1);
        var a = Math.Sin(dLat / 2) * Math.Sin(dLat / 2)
              + Math.Cos(Radiani(lat1)) * Math.Cos(Radiani(lat2)) * Math.Sin(dLng / 2) * Math.Sin(dLng / 2);
        return 2 * RazaPamantuluiKm * Math.Asin(Math.Min(1, Math.Sqrt(a)));
    }
}
