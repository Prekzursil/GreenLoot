namespace GreenLoot.Application.CereriCoordonator;

public enum TipRezultatCerere
{
    Trimisa,
    Retrimisa,
    DateInvalide,
    EmailFolosit,
    CerereInAsteptare
}

public class RezultatCerereCoordonator
{
    public TipRezultatCerere Tip { get; private init; }
    public string Mesaj { get; private init; } = "";
    public IDictionary<string, string[]> Erori { get; private init; } = new Dictionary<string, string[]>();

    public bool Succes => Tip is TipRezultatCerere.Trimisa or TipRezultatCerere.Retrimisa;

    public static RezultatCerereCoordonator Trimisa() => new()
    {
        Tip = TipRezultatCerere.Trimisa,
        Mesaj = "Cererea a fost trimisă. Vei putea intra în cont după ce un administrator o aprobă."
    };

    public static RezultatCerereCoordonator Retrimisa() => new()
    {
        Tip = TipRezultatCerere.Retrimisa,
        Mesaj = "Cererea a fost trimisă din nou. Vei putea intra în cont după ce un administrator o aprobă."
    };

    public static RezultatCerereCoordonator DateInvalide(IDictionary<string, string[]> erori) => new()
    {
        Tip = TipRezultatCerere.DateInvalide,
        Mesaj = "Datele introduse nu sunt valide.",
        Erori = erori
    };

    public static RezultatCerereCoordonator EmailFolosit() => new()
    {
        Tip = TipRezultatCerere.EmailFolosit,
        Mesaj = "Există deja un cont cu acest e-mail.",
        Erori = new Dictionary<string, string[]>
        {
            [nameof(CerereCoordonatorRequest.Email)] = ["Există deja un cont cu acest e-mail."]
        }
    };

    public static RezultatCerereCoordonator EmailContVoluntar() => new()
    {
        Tip = TipRezultatCerere.EmailFolosit,
        Mesaj = "Acest e-mail aparține unui cont de voluntar. Un cont are un singur rol, așa că pentru contul de coordonator folosește alt e-mail.",
        Erori = new Dictionary<string, string[]>
        {
            [nameof(CerereCoordonatorRequest.Email)] =
                ["Acest e-mail aparține unui cont de voluntar. Un cont are un singur rol, așa că pentru contul de coordonator folosește alt e-mail."]
        }
    };

    public static RezultatCerereCoordonator CerereInAsteptare() => new()
    {
        Tip = TipRezultatCerere.CerereInAsteptare,
        Mesaj = "Ai deja o cerere de cont de coordonator în așteptarea aprobării."
    };
}
