using GreenLoot.Application.Actiuni;

namespace GreenLoot.Application.Inscrieri;

public enum TipRezultat { Ok, Negasit, Conflict }

public class RezultatInscriere
{
    public TipRezultat Tip { get; private init; }
    public string? Mesaj { get; private init; }
    public string? StatusInscriere { get; private init; }
    public int LocuriLibere { get; private init; }

    // la retragere: a fost făcută cu mai puțin de 24 de ore înainte de începutul acțiunii
    public bool RetragereTarzie { get; private init; }

    public static RezultatInscriere Ok(string status, int locuriLibere, bool retragereTarzie = false) =>
        new() { Tip = TipRezultat.Ok, StatusInscriere = status, LocuriLibere = locuriLibere, RetragereTarzie = retragereTarzie };

    public static RezultatInscriere Negasita(string mesaj = "Acțiunea nu a fost găsită.") =>
        new() { Tip = TipRezultat.Negasit, Mesaj = mesaj };

    public static RezultatInscriere Conflict(string mesaj) =>
        new() { Tip = TipRezultat.Conflict, Mesaj = mesaj };
}

public class InscriereMeaDto : ActiuneSumarDto
{
    public string Status { get; set; } = "";
    public string StatusActiune { get; set; } = "";
    public string Eticheta { get; set; } = "";
    public DateTime InscrisLa { get; set; }

    // evaluarea (CF-V21): nota dată și termenul până la care se mai poate da
    public int? NotaMea { get; set; }
    public bool PoateEvalua { get; set; }
    public DateTime? EvaluarePanaLa { get; set; }
}

public class InscrieriMeleDto
{
    public List<InscriereMeaDto> Viitoare { get; set; } = new();
    public List<InscriereMeaDto> Incheiate { get; set; } = new();
}