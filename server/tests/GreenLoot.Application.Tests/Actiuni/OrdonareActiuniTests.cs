using GreenLoot.Application.Actiuni;

namespace GreenLoot.Application.Tests.Actiuni;

// The ordering of the public action list (design report 3.5.9, p.11):
//   relevance = 0,5 · Apr + 0,3 · Date + 0,2 · SC / 100,
//   Apr  = 1 - min(distance / 50 km, 1)  (0 when the user's location is not known),
//   Date = 1 - min(days until the action / 30, 1).
// Ties are broken by date and then by id, so pages requested one after another keep the same order.
// (ActiuniService maps a missing sort name to "relevanta"; the function itself is tested as it is.)
public class OrdonareActiuniTests
{
    private static readonly DateTime Acum = new(2026, 12, 15, 10, 0, 0, DateTimeKind.Utc);

    // the coordinates of Bucharest in the oras seed (GreenLootDbContext)
    private const double LatBucuresti = 44.4268;
    private const double LngBucuresti = 26.1025;

    // ids that order 1, 2, 3 ... whatever the order in which they are listed (000...001, 000...002, ...)
    private static Guid Id(int n) => Guid.Parse($"00000000-0000-0000-0000-{n:D12}");

    private static OrdonareActiuni.Candidat Candidat(
        int id, int zilePanaLaInceput, decimal lat = 0m, decimal lng = 0m, int coordonator = 0) =>
        new(Id(id), Acum.AddDays(zilePanaLaInceput), lat, lng, Id(coordonator));

    // a coordinator that is in no score table stands for one without a score (the neutral 50 is used)
    private static Guid[] Ordoneaza(
        IEnumerable<OrdonareActiuni.Candidat> candidati, string? ordonare,
        (double Lat, double Lng)? origine = null, IReadOnlyDictionary<Guid, long>? scoruri = null) =>
        [.. OrdonareActiuni.Ordoneaza(candidati, ordonare ?? "", origine, scoruri ?? new Dictionary<Guid, long>(), Acum)];

    private static Dictionary<Guid, long> Scoruri(params (int Coordonator, long Scor)[] pare) =>
        pare.ToDictionary(p => Id(p.Coordonator), p => p.Scor);

    // ---------- the names of the orderings ----------

    [Fact]
    public void CelePatruOrdonari_AuNumeleDinRaport()
    {
        Assert.Equal(
            new[] { "apropiere", "data", "relevanta", "scor" },
            OrdonareActiuni.Toate.OrderBy(n => n, StringComparer.Ordinal).ToArray());

        Assert.Equal("relevanta", OrdonareActiuni.Relevanta);
        Assert.Equal("data", OrdonareActiuni.Data);
        Assert.Equal("apropiere", OrdonareActiuni.Apropiere);
        Assert.Equal("scor", OrdonareActiuni.Scor);
    }

    [Fact]
    public void ScorulNeutruAlCoordonatorului_Este50()
    {
        // 3.5.9: "coordonatorii cu mai putin de 2 actiuni validate ... au rang Nou si, pentru ordonare,
        // scor neutru 50"
        Assert.Equal(50, OrdonareActiuni.ScorNeutru);
    }

    // ---------- relevance ----------

    [Theory]
    [InlineData(null, 0.0, 100.0, 0.5)]       // without the location Apr = 0
    [InlineData(0.0, 0.0, 100.0, 1.0)]        // here, right now, top score
    [InlineData(25.0, 15.0, 50.0, 0.5)]       // half of each component
    [InlineData(10.0, 10.0, 80.0, 0.5 * 0.8 + 0.3 * (20.0 / 30) + 0.2 * 0.8)]
    [InlineData(50.0, 0.0, 100.0, 0.5)]       // 50 km is the end of the radius: Apr = 0
    [InlineData(500.0, 0.0, 100.0, 0.5)]      // farther than 50 km Apr stays 0
    [InlineData(0.0, 30.0, 100.0, 0.7)]       // 30 days ahead is the horizon: Date = 0
    [InlineData(0.0, 300.0, 100.0, 0.7)]      // beyond 30 days Date stays 0
    [InlineData(0.0, -5.0, 100.0, 1.0)]       // an action that already started counts as "today"
    public void Relevanta_EsteMediaPonderataApropiereDataScor(double? distantaKm, double zile, double scor, double asteptata)
    {
        var relevanta = OrdonareActiuni.CalculeazaRelevanta(distantaKm, zile, scor);

        Assert.Equal(asteptata, relevanta, 10);
        Assert.InRange(relevanta, 0.0, 1.0);
    }

    // ---------- distance ----------

    [Fact]
    public void Distanta_UnGradPeEcuator_EsteDeAproximativ111Km()
    {
        // 2 · π · 6371 km / 360
        Assert.Equal(111.19, OrdonareActiuni.DistantaKm(0, 0, 0, 1), 2);
    }

    [Fact]
    public void Distanta_EsteZeroInAcelasiPunct_SiSimetrica()
    {
        Assert.Equal(0.0, OrdonareActiuni.DistantaKm(LatBucuresti, LngBucuresti, LatBucuresti, LngBucuresti), 9);

        var dus = OrdonareActiuni.DistantaKm(LatBucuresti, LngBucuresti, 45.7983, 24.1256);
        var intors = OrdonareActiuni.DistantaKm(45.7983, 24.1256, LatBucuresti, LngBucuresti);

        Assert.Equal(dus, intors, 9);
    }

    [Fact]
    public void DistantaBucurestiSibiu_EsteDeAproximativ217Km_PesteRazaDe50Km()
    {
        // the coordinates of the two cities in the oras seed
        var distanta = OrdonareActiuni.DistantaKm(LatBucuresti, LngBucuresti, 45.7983, 24.1256);

        Assert.InRange(distanta, 215.0, 220.0);
        Assert.Equal(0.5, OrdonareActiuni.CalculeazaRelevanta(distanta, 0.0, 100.0), 10); // Apr = 0 so far away
    }

    // ---------- the orderings ----------

    [Theory]
    [InlineData("")]
    [InlineData("data")]
    [InlineData("nu-exista")]
    public void OrdonareaDupaData_SiUnNumeNecunoscut_AranjeazaCrescatorDupaInceput(string ordonare)
    {
        OrdonareActiuni.Candidat[] candidati = [Candidat(1, 29), Candidat(2, 1)];

        Guid[] asteptat = [Id(2), Id(1)];

        Assert.Equal(asteptat, Ordoneaza(candidati, ordonare));
    }

    [Fact]
    public void LaEgalitate_DeparteazaDataApoiIdul()
    {
        // same start: the smaller id comes first, whatever the input order
        OrdonareActiuni.Candidat[] candidati = [Candidat(3, 5), Candidat(1, 5), Candidat(2, 5)];

        Guid[] asteptat = [Id(1), Id(2), Id(3)];

        Assert.Equal(asteptat, Ordoneaza(candidati, OrdonareActiuni.Data));
        Assert.Equal(asteptat, Ordoneaza(candidati, OrdonareActiuni.Scor)); // same score for all three
    }

    [Fact]
    public void OrdonareaDupaScor_EsteDescrescatoare_CoordonatorulFaraScorAreScorulNeutru50()
    {
        // the dates run against the scores, so only the score can decide
        OrdonareActiuni.Candidat[] candidati =
        [
            Candidat(1, 40, coordonator: 1),  // score 80
            Candidat(2, 30, coordonator: 2),  // no score -> 50
            Candidat(3, 20, coordonator: 3),  // score 20
            Candidat(4, 10, coordonator: 4),  // score 60
        ];
        var scoruri = Scoruri((1, 80), (3, 20), (4, 60));

        Guid[] asteptat = [Id(1), Id(4), Id(2), Id(3)];

        Assert.Equal(asteptat, Ordoneaza(candidati, OrdonareActiuni.Scor, scoruri: scoruri));
    }

    [Fact]
    public void OrdonareaDupaScor_PuneUnCoordonatorFaraScor_IntreScorurile60Si40()
    {
        // 50 is a real score for the ordering, not a missing one
        OrdonareActiuni.Candidat[] candidati =
        [
            Candidat(1, 1, coordonator: 1),  // no score -> 50
            Candidat(2, 1, coordonator: 2),  // 60
            Candidat(3, 1, coordonator: 3),  // 40
        ];
        var scoruri = Scoruri((2, 60), (3, 40));

        Guid[] asteptat = [Id(2), Id(1), Id(3)];

        Assert.Equal(asteptat, Ordoneaza(candidati, OrdonareActiuni.Scor, scoruri: scoruri));
    }

    [Fact]
    public void OrdonareaDupaApropiere_PuneIntaiCeaMaiApropiataActiune()
    {
        // about 5.6 km, 55.6 km and 22.2 km north of the user (same longitude); the dates are in the opposite order
        decimal lng = (decimal)LngBucuresti;
        OrdonareActiuni.Candidat[] candidati =
        [
            Candidat(1, 1, lat: 44.4768m, lng: lng),
            Candidat(2, 2, lat: 44.9268m, lng: lng),
            Candidat(3, 3, lat: 44.6268m, lng: lng),
        ];
        (double Lat, double Lng) bucuresti = (LatBucuresti, LngBucuresti);

        Guid[] asteptat = [Id(1), Id(3), Id(2)];

        Assert.Equal(asteptat, Ordoneaza(candidati, OrdonareActiuni.Apropiere, origine: bucuresti));
    }

    [Fact]
    public void OrdonareaDupaApropiere_FaraLocatiaUtilizatorului_EsteDupaData()
    {
        OrdonareActiuni.Candidat[] candidati =
        [
            Candidat(1, 9, lat: 44.4768m, lng: (decimal)LngBucuresti),
            Candidat(2, 1, lat: 44.9268m, lng: (decimal)LngBucuresti),
        ];

        Guid[] asteptat = [Id(2), Id(1)];

        Assert.Equal(asteptat, Ordoneaza(candidati, OrdonareActiuni.Apropiere, origine: null));
    }

    [Fact]
    public void OrdonareaDupaRelevanta_PreferaApropiataSiBineNotata_ChiarDacaEMaiDepartateInTimp()
    {
        // A: in 29 days, at the user's location, top score        -> 0,5 + 0,3 · 1/30 + 0,2 = 0,71
        // B: tomorrow, 50 km away, average score                  -> 0 + 0,3 · 29/30 + 0,1 = 0,39
        // C: tomorrow, far away (over the 50 km), top score       -> 0 + 0,3 · 29/30 + 0,2 = 0,49
        // By date B and C would come first; by relevance A is the most interesting action.
        decimal lng = (decimal)LngBucuresti;
        OrdonareActiuni.Candidat[] candidati =
        [
            Candidat(1, 1, lat: 44.8768m, lng: lng, coordonator: 2),   // ~50 km north
            Candidat(2, 29, lat: (decimal)LatBucuresti, lng: lng, coordonator: 1),
            Candidat(3, 1, lat: 46.0m, lng: lng, coordonator: 1),      // ~175 km north
        ];
        var scoruri = Scoruri((1, 100), (2, 50));
        (double Lat, double Lng) bucuresti = (LatBucuresti, LngBucuresti);

        Guid[] asteptat = [Id(2), Id(3), Id(1)];

        Assert.Equal(asteptat, Ordoneaza(candidati, OrdonareActiuni.Relevanta, origine: bucuresti, scoruri: scoruri));
    }

    [Fact]
    public void OrdonareaDupaRelevanta_FaraLocatie_TineSeamaDoarDeDataSiScor()
    {
        // Apr = 0 for everybody:
        //   C: in 10 days, score 100 -> 0,40      D: in 10 days, score 0 -> 0,20
        //   E: in 2 days, score 0    -> 0,28      F: in 20 days, score 100 -> 0,30
        OrdonareActiuni.Candidat[] candidati =
        [
            Candidat(1, 2, coordonator: 4),    // E
            Candidat(2, 20, coordonator: 1),   // F
            Candidat(3, 10, coordonator: 1),   // C
            Candidat(4, 10, coordonator: 4),   // D
        ];
        var scoruri = Scoruri((1, 100), (4, 0));

        Guid[] asteptat = [Id(3), Id(2), Id(1), Id(4)];

        Assert.Equal(asteptat, Ordoneaza(candidati, OrdonareActiuni.Relevanta, scoruri: scoruri));
    }

    [Fact]
    public void Ordonarea_ReturneazaFiecareIdPrimit_ExactlyOnce()
    {
        OrdonareActiuni.Candidat[] candidati = [Candidat(1, 3), Candidat(2, 1), Candidat(3, 2)];
        Guid[] toate = [.. candidati.Select(c => c.Id).Order()];

        foreach (var ordonare in OrdonareActiuni.Toate)
        {
            var rezultat = Ordoneaza(candidati, ordonare);

            Assert.Equal(3, rezultat.Length);
            Assert.Equal(toate, rezultat.Order().ToArray());
        }
    }
}
