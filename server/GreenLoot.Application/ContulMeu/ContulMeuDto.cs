using System.ComponentModel.DataAnnotations;
using GreenLoot.Application.Auth;

namespace GreenLoot.Application.ContulMeu;

public class ContulMeuDto
{
    public string Email { get; set; } = "";
    public string Nume { get; set; } = "";
    public string Prenume { get; set; } = "";
    public string Rol { get; set; } = "";
    public int OrasId { get; set; }
    public string Oras { get; set; } = "";
    public string Regiune { get; set; } = "";

    // doar pentru coordonator
    public string? Institutie { get; set; }

    public DateTime? ConsimtamantLa { get; set; }
    public DateTime CreatLa { get; set; }

    // null când orașul se poate schimba acum
    public DateTime? OrasModificabilDin { get; set; }
}

// aceleași reguli ca la înregistrare; e-mailul nu se modifică (e numele de autentificare)
public class ModificareContRequest
{
    [Required(ErrorMessage = "Numele este obligatoriu.")]
    [MaxLength(60, ErrorMessage = "Numele poate avea cel mult 60 de caractere.")]
    public string Nume { get; set; } = "";

    [Required(ErrorMessage = "Prenumele este obligatoriu.")]
    [MaxLength(60, ErrorMessage = "Prenumele poate avea cel mult 60 de caractere.")]
    public string Prenume { get; set; } = "";

    [Range(1, int.MaxValue, ErrorMessage = "Alege orașul de reședință.")]
    public int OrasId { get; set; }
}

public class SchimbareParolaRequest
{
    // parola are și o lungime maximă, ca la înregistrare și la cererea de coordonator (SEC-14)
    private const int LungimeMaximaParola = 128;

    [Required(ErrorMessage = "Introdu parola curentă.")]
    [MaxLength(LungimeMaximaParola, ErrorMessage = "Parola poate avea cel mult 128 de caractere.")]
    public string ParolaCurenta { get; set; } = "";

    [Required(ErrorMessage = "Parola nouă este obligatorie.")]
    [MaxLength(LungimeMaximaParola, ErrorMessage = "Parola poate avea cel mult 128 de caractere.")]
    public string ParolaNoua { get; set; } = "";
}

public enum EroareContulMeu
{
    DateInvalide,
    ContInactiv,
    Conflict
}

public class RezultatContulMeu
{
    public ContulMeuDto? Cont { get; private init; }

    // tokenul proaspăt de după schimbarea parolei (Cont e atunci null)
    public TokenGenerat? TokenNou { get; private init; }
    public EroareContulMeu? Eroare { get; private init; }
    public string Mesaj { get; private init; } = "";
    public IDictionary<string, string[]> Erori { get; private init; } = new Dictionary<string, string[]>();

    public bool Succes => Eroare is null;

    public static RezultatContulMeu Reusit(ContulMeuDto? cont) => new() { Cont = cont };

    public static RezultatContulMeu ParolaSchimbata(TokenGenerat token) => new() { TokenNou = token };

    public static RezultatContulMeu DateInvalide(string camp, IEnumerable<string> mesaje) => new()
    {
        Eroare = EroareContulMeu.DateInvalide,
        Mesaj = "Datele introduse nu sunt valide.",
        Erori = new Dictionary<string, string[]> { [camp] = mesaje.ToArray() }
    };

    public static RezultatContulMeu Respins(string mesaj) => new()
    {
        Eroare = EroareContulMeu.DateInvalide,
        Mesaj = mesaj
    };

    public static RezultatContulMeu ContInactiv() => new()
    {
        Eroare = EroareContulMeu.ContInactiv,
        Mesaj = "Contul nu mai este activ."
    };

    public static RezultatContulMeu Conflict() => new()
    {
        Eroare = EroareContulMeu.Conflict,
        Mesaj = "Datele contului au fost modificate între timp. Reîncarcă pagina."
    };
}
