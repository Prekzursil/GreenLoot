namespace GreenLoot.Application.Actiuni;

// Ce trimite formularul W08, la propunere și la modificare.
// Datele Inceput și Sfarsit vin în UTC.
public class ActiuneRequest
{
    public string Titlu { get; set; } = "";
    public int OrasId { get; set; }
    public string? Descriere { get; set; }
    public DateTime Inceput { get; set; }
    public DateTime Sfarsit { get; set; }
    public int NrLocuri { get; set; }
    public List<int> MaterialeIds { get; set; } = new();
    public string? Echipament { get; set; }
    public string? Tinuta { get; set; }
    public string? Instructiuni { get; set; }

    // punctul de întâlnire; dacă lipsește, se folosesc coordonatele orașului
    public decimal? Lat { get; set; }
    public decimal? Lng { get; set; }
}

// Ce primește formularul când modifici o acțiune (datele curente + motivul respingerii).
public class ActiuneFormularDto
{
    public Guid Id { get; set; }
    public string Slug { get; set; } = "";
    public string Status { get; set; } = "";
    public string Titlu { get; set; } = "";
    public int OrasId { get; set; }
    public string Descriere { get; set; } = "";
    public DateTime Inceput { get; set; }
    public DateTime Sfarsit { get; set; }
    public int NrLocuri { get; set; }
    public List<int> MaterialeIds { get; set; } = new();
    public string? Echipament { get; set; }
    public string? Tinuta { get; set; }
    public string? Instructiuni { get; set; }
    public decimal Lat { get; set; }
    public decimal Lng { get; set; }
    public int NrInscrisi { get; set; }

    // doar pentru o acțiune RESPINSA: ultimul motiv scris de admin în jurnalul de audit
    public string? MotivRespingere { get; set; }
}

// Răspunsul după propunere / modificare.
public class RaspunsActiune
{
    public Guid Id { get; set; }
    public string Slug { get; set; } = "";
    public string Status { get; set; } = "";
}

// Un material din lista pentru formular.
public class MaterialDto
{
    public int Id { get; set; }
    public string Denumire { get; set; } = "";
}

public enum TipRezultatActiune { Ok, Negasit, Interzis, Conflict, Invalid }

// Ce întoarce serviciul; controllerul îl transformă în 200, 404, 403, 409 sau 400.
public class RezultatActiune<T>
{
    public TipRezultatActiune Tip { get; private init; }
    public T? Valoare { get; private init; }
    public string? Mesaj { get; private init; }
    public Dictionary<string, string[]>? Erori { get; private init; }

    public static RezultatActiune<T> Ok(T valoare) =>
        new() { Tip = TipRezultatActiune.Ok, Valoare = valoare };

    public static RezultatActiune<T> Negasita(string mesaj = "Acțiunea nu a fost găsită.") =>
        new() { Tip = TipRezultatActiune.Negasit, Mesaj = mesaj };

    public static RezultatActiune<T> Interzis(string mesaj) =>
        new() { Tip = TipRezultatActiune.Interzis, Mesaj = mesaj };

    public static RezultatActiune<T> Conflict(string mesaj) =>
        new() { Tip = TipRezultatActiune.Conflict, Mesaj = mesaj };

    public static RezultatActiune<T> Invalid(Dictionary<string, string[]> erori) =>
        new() { Tip = TipRezultatActiune.Invalid, Erori = erori };
}