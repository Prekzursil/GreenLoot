using System.Globalization;
using System.Text;
using GreenLoot.Application.Common;

namespace GreenLoot.Application.Istoric;

// Exportul CSV al istoricului voluntarului (CF-V17), scris la cerere din participările validate pe care le
// arată și GET /api/eu/istoric, în aceeași ordine. Formatul: separator „;”, sfârșit de rând CRLF și BOM UTF-8
// la început, ca fișierul să se deschidă direct în Excelul cu setările românești. Numerele întregi rămân în
// formatul invariant; orele validate, singura coloană cu zecimale, se scriu cu virgulă zecimală, între
// ghilimele (vezi Ore); datele sunt zilele acțiunii (yyyy-MM-dd) în fusul orar al aplicației.
public static class CsvIstoric
{
    public const string TipContinut = "text/csv; charset=utf-8";

    private const char Separator = ';';

    // fiecare rând se termină cu CRLF (RFC 4180), inclusiv ultimul
    private const string SfarsitRand = "\r\n";

    public static readonly string[] Antet =
    [
        "Acțiune", "Oraș", "Organizație", "Data acțiunii", "Ore validate", "XP", "Detalii XP", "Frunze", "Nota ta"
    ];

    public sealed record Rezultat(byte[] Octeti, string NumeFisier);

    // numele fișierului: data cererii, în fusul orar al aplicației și în calendarul gregorian, indiferent de
    // setările de limbă ale serverului
    public static string NumeFisier(DateTime acum, FusOrar fus) =>
        "greenloot-istoric-" + fus.InLocal(acum).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + ".csv";

    // antetul Content-Disposition al răspunsului, în forma din specificație (CF-V17): numele fișierului are doar
    // litere, cifre, linii și puncte, deci între ghilimele nu are ce fi evitat
    public static string AntetAtasament(string numeFisier) => $"attachment; filename=\"{numeFisier}\"";

    public static Rezultat Scrie(IEnumerable<ParticipareIstoricDto> participari, DateTime acum, FusOrar fus)
    {
        var text = new StringBuilder();
        // BOM-ul UTF-8 (EF BB BF): fără el Excelul citește greșit diacriticele
        text.Append('\uFEFF');
        text.Append(string.Join(Separator, Antet));
        foreach (var p in participari)
        {
            text.Append(SfarsitRand);
            text.Append(string.Join(Separator, Celule(p, fus)));
        }

        return new Rezultat(
            Encoding.UTF8.GetBytes(text.Append(SfarsitRand).ToString()),
            NumeFisier(acum, fus));
    }

    private static string[] Celule(ParticipareIstoricDto p, FusOrar fus) =>
    [
        Celula(p.Titlu),
        Celula(p.Oras),
        Celula(p.Organizatie),
        fus.InLocal(p.Inceput).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        Ore(p.Ore),
        Numar(p.Xp),
        // XP-ul pe motive, ca pe pagină („Participare 77 · Explorator 15”), despărțit prin virgulă
        Celula(string.Join(", ", p.Detalii.Select(d => $"{d.Eticheta} {Numar(d.Xp)}"))),
        Numar(p.Frunze),
        p.Nota is int nota ? Numar(nota) : ""
    ];

    // numerele merg în format invariant, întotdeauna cu punctul zecimal, indiferent de limba serverului
    public static string Numar(IFormattable valoare) => valoare.ToString(null, CultureInfo.InvariantCulture);

    // orele validate sunt singura coloană cu zecimale. Fișierul are separatorul „;” pentru Excelul cu
    // setările românești, iar acolo punctul e separator de mii, nu de zecimale: „5.7” ar fi citit 57. De
    // aceea se scriu cu virgulă zecimală, între ghilimele („5,7”), ca și pe pagină; coloana se recunoaște
    // după antet, deci un program care citește fișierul știe să citească virgula.
    public static string Ore(decimal ore) =>
        "\"" + ore.ToString(null, CultureInfo.InvariantCulture).Replace('.', ',') + "\"";

    // un câmp de text care conține separatorul, ghilimele sau o trecere la rând se pune între ghilimele, cu
    // ghilimelele din el dublate. Unul care începe, după spații, cu =, +, - sau @ primește un apostrof în față:
    // Excelul l-ar citi ca formulă (CSV injection). Numerele negative nu sunt texte, deci rămân cum sunt.
    public static string Celula(string? text)
    {
        var valoare = IncepeCuFormula(text ?? "") ? "'" + text : text ?? "";
        return valoare.IndexOfAny([Separator, '"', '\r', '\n']) < 0
            ? valoare
            : "\"" + valoare.Replace("\"", "\"\"") + "\"";
    }

    public static bool IncepeCuFormula(string text)
    {
        var i = 0;
        while (i < text.Length && char.IsWhiteSpace(text[i]))
        i++;

        return i < text.Length && text[i] is '=' or '+' or '-' or '@';
    }
}
