namespace GreenLoot.Application.Auth;

public enum EroareAuth
{
    DateInvalide,
    EmailFolosit,
    CredentialeInvalide,
    ContSuspendat
}

// Rezultatul unei operații de autentificare / înregistrare
// Controllerul îl transformă în codul HTTP potrivit (200/201, 400, 401, 403, 409)
public class RezultatAuth
{
    public AutentificareResponse? Raspuns { get; private init; }
    public EroareAuth? Eroare { get; private init; }
    public string Mesaj { get; private init; } = "";

    // erorile pe câmpuri (cheia = numele proprietății din cerere)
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

    // același mesaj pentru email inexistent și parolă greșită, ca să nu se afle ce conturi există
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
}
