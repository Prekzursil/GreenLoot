using System.Text.Json;
using GreenLoot.Domain.Audit;
using GreenLoot.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace GreenLoot.Application.Common;

// o intrare din jurnalul de audit, cu datele de care au nevoie funcțiile din InterogariJurnal
public readonly record struct IntrareJurnal(long Id, string EntitateId, string Operatie, string Detalii, DateTime La);

public static class InterogariJurnal
{
    // operațiile din jurnal prin care administratorul hotărăște asupra unei acțiuni și lasă un motiv: respingerea și
    // retragerea ei. Coordonatorul vede motivul celei din urmă dintre ele. Retragerea voluntarului
    // (OperatiiAudit.RetragereActiune) e un alt eveniment, cu alt nume de operație, deci nu se amestecă cu ele
    public static readonly IReadOnlyList<string> DeciziiAsupraActiunii =
    [
        OperatiiAudit.RespingereActiune, OperatiiAudit.RetragereActiuneAdmin
    ];

    // operațiile prin care o acțiune ajunge aprobată: publicarea directă a coordonatorului și aprobarea ei prin
    // moderare. Din ele se vede dacă acțiunea e „publicată direct” (PublicarileDirecte)
    public static readonly IReadOnlyList<string> AprobariAleActiunii =
    [
        OperatiiAudit.PublicareDirectaActiune, OperatiiAudit.AprobareActiune
    ];

    // motivul din ultima intrare a fiecărei entități pentru operația dată (ex. motivul respingerii)
    public static Task<IReadOnlyDictionary<string, string>> UltimeleMotiveAsync(this IGreenLootDbContext db,
        string operatie, IReadOnlyCollection<string> entitateIds, CancellationToken ct = default) =>
        UltimeleMotiveAsync(db, [operatie], entitateIds, ct);

    // motivul din cea mai nouă intrare a fiecărei entități, printre mai multe operații (ex. DeciziiAsupraActiunii):
    // la o acțiune respinsă sau retrasă de administrator, coordonatorul vede motivul deciziei din urmă, oricare ar fi fost ea
    public static async Task<IReadOnlyDictionary<string, string>> UltimeleMotiveAsync(this IGreenLootDbContext db,
        IReadOnlyCollection<string> operatii, IReadOnlyCollection<string> entitateIds, CancellationToken ct = default) =>
        MotiveleCeleMaiNoi(await IntrariAsync(db, operatii, entitateIds, ct));

    // data ultimei intrări a fiecărei entități pentru operația dată (ex. data retrimiterii unei cereri)
    public static async Task<IReadOnlyDictionary<string, DateTime>> UltimeleDateAsync(this IGreenLootDbContext db,
        string operatie, IReadOnlyCollection<string> entitateIds, CancellationToken ct = default) =>
        CeleMaiNoi(await IntrariAsync(db, [operatie], entitateIds, ct))
            .ToDictionary(i => i.EntitateId, i => i.La.LaUtc());

    // pentru acțiunile date (prin id), data publicării directe a celor publicate direct. Publicarea directă nu are o
    // coloană, iar intrarea ei rămâne în jurnal și după ce acțiunea a fost retrasă și aprobată apoi prin moderare,
    // de aceea hotărăște regula din PublicarileDirecte, nu dacă intrarea există
    public static async Task<IReadOnlyDictionary<string, DateTime>> PublicarileDirecteAsync(this IGreenLootDbContext db,
        IReadOnlyCollection<string> actiuneIds, CancellationToken ct = default) =>
        PublicarileDirecte(await IntrariAsync(db, AprobariAleActiunii, actiuneIds, ct));

    // ---------- alegerile pure, fără bază de date ----------

    // pentru fiecare entitate, motivul celei mai noi intrări: după dată, iar la aceeași dată după id (ordinea în care
    // s-au scris). Dacă cea mai nouă intrare nu are motiv, entitatea nu primește niciunul
    public static IReadOnlyDictionary<string, string> MotiveleCeleMaiNoi(IEnumerable<IntrareJurnal> intrari)
    {
        var rezultat = new Dictionary<string, string>();
        foreach (var intrare in CeleMaiNoi(intrari))
        {
            var motiv = CitesteMotiv(intrare.Detalii);
            if (motiv is not null)
            {
                rezultat[intrare.EntitateId] = motiv;
            }
        }
        return rezultat;
    }

    // pentru fiecare entitate, cea mai nouă intrare: după dată, iar la aceeași dată după id
    public static IEnumerable<IntrareJurnal> CeleMaiNoi(IEnumerable<IntrareJurnal> intrari) =>
        intrari.GroupBy(i => i.EntitateId)
            .Select(g => g.OrderByDescending(i => i.La).ThenByDescending(i => i.Id).First());

    // pentru fiecare acțiune, data publicării directe, dar numai dacă acțiunea e publicată direct: adică dacă cea
    // mai nouă dintre intrările ei de publicare directă și de aprobare prin moderare e publicarea directă. Una
    // publicată direct, retrasă, corectată și apoi aprobată de administrator nu mai e publicată direct, deși
    // intrarea de publicare i-a rămas în jurnal. Intrările cu alte operații nu se iau în seamă
    public static IReadOnlyDictionary<string, DateTime> PublicarileDirecte(IEnumerable<IntrareJurnal> intrari) =>
        CeleMaiNoi(intrari.Where(i => AprobariAleActiunii.Contains(i.Operatie)))
            .Where(i => i.Operatie == OperatiiAudit.PublicareDirectaActiune)
            .ToDictionary(i => i.EntitateId, i => i.La.LaUtc());

    // ---------- citirile ----------

    // toate intrările entităților date pentru operațiile date, nu numai ultima: din ele se alege cea mai nouă.
    // Publică, ca SQL-ul ei să se poată vedea fără bază de date (EF.Constant cu două liste într-o interogare)
    public static IQueryable<JurnalAudit> Intrarile(this IGreenLootDbContext db,
        IReadOnlyCollection<string> operatii, IReadOnlyCollection<string> entitateIds)
    {
        var lista = entitateIds.Distinct().ToArray();
        var operatiiDistincte = operatii.Distinct().ToArray();

        return db.JurnalAudit
            .AsNoTracking()
            .Where(j => EF.Constant(operatiiDistincte).Contains(j.Operatie) && EF.Constant(lista).Contains(j.EntitateId));
    }

    private static async Task<List<IntrareJurnal>> IntrariAsync(
        IGreenLootDbContext db, IReadOnlyCollection<string> operatii, IReadOnlyCollection<string> entitateIds, CancellationToken ct)
    {
        if (entitateIds.Count == 0 || operatii.Count == 0)
        {
            return [];
        }

        return (await Intrarile(db, operatii, entitateIds)
                .Select(j => new { j.Id, j.EntitateId, j.Operatie, j.Detalii, j.La })
                .ToListAsync(ct))
            .Select(j => new IntrareJurnal(j.Id, j.EntitateId, j.Operatie, j.Detalii, j.La))
            .ToList();
    }

    private static string? CitesteMotiv(string detalii)
    {
        try
        {
            using var json = JsonDocument.Parse(detalii);
            return json.RootElement.ValueKind == JsonValueKind.Object
                   && json.RootElement.TryGetProperty("motiv", out var motiv)
                   && motiv.ValueKind == JsonValueKind.String
                ? motiv.GetString()
                : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
