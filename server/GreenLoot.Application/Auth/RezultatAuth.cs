namespace GreenLoot.Application.Auth;

public enum EroareAuth
{
    DateInvalide,
    EmailFolosit,
    CredentialeInvalide,
    ContSuspendat,
    CerereInAsteptare,
    CerereRespinsa
}


public class RezultatAuth
{
    public AutentificareResponse? Raspuns { get; private init; }
    public EroareAuth? Eroare { get; private init; }
    public string Mesaj { get; private init; } = "";

    
    public IDictionary<string, string[]> Erori { get; private init; } = new Dictionary<string, string[]>();

    public bool Succes => Eroare is null;

    public static RezultatAuth Reusit(AutentificareResponse raspuns) => new()
    {
        Raspuns = raspuns
    };

    public static RezultatAuth DateInvalide(IDictionary<string, string[]> erori) => new()
    {
        Eroare = EroareAuth.DateInvalide,
        Mesaj = "Datele introduse nu sunt valide.",
        Erori = erori
    };

    public static RezultatAuth EmailFolosit() => new()
    {
        Eroare = EroareAuth.EmailFolosit,
        Mesaj = "Există deja un cont cu acest e-mail.",
        Erori = new Dictionary<string, string[]>
        {
            [nameof(InregistrareRequest.Email)] = ["Există deja un cont cu acest e-mail."]
        }
    };

    
    public static RezultatAuth CredentialeInvalide() => new()
    {
        Eroare = EroareAuth.CredentialeInvalide,
        Mesaj = "E-mailul sau parola nu sunt corecte."
    };

    public static RezultatAuth ContSuspendat() => new()
    {
        Eroare = EroareAuth.ContSuspendat,
        Mesaj = "Contul este suspendat."
    };

    public static RezultatAuth CerereInAsteptare() => new()
    {
        Eroare = EroareAuth.CerereInAsteptare,
        Mesaj = "Cererea ta de cont de coordonator este în așteptarea aprobării."
    };

    public static RezultatAuth CerereRespinsa(string? motiv) => new()
    {
        Eroare = EroareAuth.CerereRespinsa,
        Mesaj = string.IsNullOrWhiteSpace(motiv)
            ? "Cererea ta de cont de coordonator a fost respinsă. Poți trimite o cerere nouă."
            : $"Cererea ta de cont de coordonator a fost respinsă. Motiv: {motiv.Trim().TrimEnd('.')}. Poți trimite o cerere nouă."
    };
}
