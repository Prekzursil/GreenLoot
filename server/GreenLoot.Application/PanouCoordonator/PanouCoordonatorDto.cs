using System.ComponentModel.DataAnnotations;

namespace GreenLoot.Application.PanouCoordonator;

public class ActiuneCoordonatorDto
{
    public Guid Id { get; set; }
    public string Slug { get; set; } = "";
    public string Titlu { get; set; } = "";
    public string Oras { get; set; } = "";
    public DateTime Inceput { get; set; }
    public DateTime Sfarsit { get; set; }
    public int NrLocuri { get; set; }
    public int NrInscrisi { get; set; }
    public string Status { get; set; } = "";
    public string? MotivRespingere { get; set; }
    public string? MotivAnulare { get; set; }
    public DateTime? AnulataLa { get; set; }
    public bool PoateModifica { get; set; }
    public bool PoateAnula { get; set; }
    public bool PoateValida { get; set; }
}

public class AnulareRequest
{
    [Required(ErrorMessage = "Alege motivul anulării.")]
    public string Motiv { get; set; } = "";
}

public enum TipRezultatAnulare { Ok, DateInvalide, Negasit, Interzis, Conflict }

public class RezultatAnulare
{
    public TipRezultatAnulare Tip { get; private init; }
    public string Mesaj { get; private init; } = "";
    public IDictionary<string, string[]> Erori { get; private init; } = new Dictionary<string, string[]>();

    public static RezultatAnulare Ok() =>
        new() { Tip = TipRezultatAnulare.Ok, Mesaj = "Acțiunea a fost anulată." };

    public static RezultatAnulare MotivInvalid() => new()
    {
        Tip = TipRezultatAnulare.DateInvalide,
        Mesaj = "Motivul anulării nu este valid.",
        Erori = new Dictionary<string, string[]>
        {
            [nameof(AnulareRequest.Motiv)] = ["Motivul trebuie să fie METEO, FORTA_MAJORA sau ALTUL."]
        }
    };

    public static RezultatAnulare Negasit() =>
        new() { Tip = TipRezultatAnulare.Negasit, Mesaj = "Acțiunea nu a fost găsită." };

    public static RezultatAnulare Interzis() =>
        new() { Tip = TipRezultatAnulare.Interzis, Mesaj = "Poți anula doar acțiunile tale." };

    public static RezultatAnulare Conflict(string mesaj) =>
        new() { Tip = TipRezultatAnulare.Conflict, Mesaj = mesaj };
}
