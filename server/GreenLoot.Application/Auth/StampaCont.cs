using System.Security.Cryptography;

namespace GreenLoot.Application.Auth;

// Ștampa de securitate a contului: valoarea din coloana security_stamp a utilizatorului, pe care Identity o
// scrie nouă la crearea contului și la orice schimbare de parolă. Tokenul o poartă (ClaimeToken.Stamp), iar
// StareContMiddleware primește tokenul numai dacă ștampa lui e cea a contului: un token rămas de la înaintea
// schimbării sau a resetării parolei nu mai e bun, chiar dacă nu a expirat încă (R-67).
//
// O ștampă cu prefixul de mai jos marchează „parola a fost generată de administrator și trebuie schimbată”:
// până la schimbarea parolei trec numai pagina contului, schimbarea parolei și notificările. Identity scrie la
// schimbarea parolei o ștampă nouă, fără prefix, deci restricția se ridică singură.
public static class StampaCont
{
    // prefixul unei ștampe care cere schimbarea parolei; după el urmează o valoare nouă, aleatoare
    public const string PrefixParolaDeSchimbat = "reset:";

    // refuzul (403) al unui cont cu parola generată poartă marcajul de mai jos, după care îl recunoaște clientul:
    // câmpul din ProblemDetails și valoarea lui
    public const string CampMarcaj = "cod";
    public const string MarcajParolaDeSchimbat = "parola_de_schimbat";

    public const string MesajParolaDeSchimbat =
        "Parola a fost generată și trebuie schimbată. Schimb-o din pagina Contul meu înainte de a continua.";

    // ce trece cu parola generată: citirea paginii contului, schimbarea parolei și tot ce e sub notificări
    private const string CaleaContului = "/api/cont";
    private const string CaleaParolei = "/api/cont/parola";
    private const string CaleaNotificarilor = "/api/eu/notificari";

    // o ștampă nouă care cere schimbarea parolei: prefixul în fața unei valori aleatoare (16 octeți, în hexazecimal)
    public static string CuParolaDeSchimbat() =>
        PrefixParolaDeSchimbat + Convert.ToHexString(RandomNumberGenerator.GetBytes(16));

    // true pentru o ștampă care cere schimbarea parolei
    public static bool CereSchimbareaParolei(string? stampa) =>
        stampa?.StartsWith(PrefixParolaDeSchimbat, StringComparison.Ordinal) == true;

    // true când ștampa din token e cea a contului, semn cu semn. O valoare lipsă și una goală sunt același
    // lucru, deci un token fără ștampă (emis înaintea acestei verificări) trece numai pentru un cont fără ștampă
    public static bool Corespunde(string? stampaDinToken, string? stampaCont) =>
        string.Equals(stampaDinToken ?? "", stampaCont ?? "", StringComparison.Ordinal);

    // true pentru o cerere care trece și cu parola generată. Calea se compară ca la rutare: fără să țină seama
    // de majuscule și fără bara de la capăt. Tot ce e sub calea notificărilor trece; celelalte două căi trec
    // numai exact, fiecare cu metoda ei
    public static bool TreceCuParolaDeSchimbat(string? cale, string? metoda)
    {
        var calea = cale?.TrimEnd('/') ?? "";

        if (EsteSubCaleaNotificarilor(calea))
        {
            return true;
        }

        return Este("GET", CaleaContului) || Este("PUT", CaleaParolei);

        static bool EsteSubCaleaNotificarilor(string cale) =>
            cale.Length >= CaleaNotificarilor.Length
            && cale.StartsWith(CaleaNotificarilor, StringComparison.OrdinalIgnoreCase)
            && (cale.Length == CaleaNotificarilor.Length || cale[CaleaNotificarilor.Length] == '/');

        bool Este(string metodaAsteptata, string caleAsteptata) =>
            string.Equals(metoda, metodaAsteptata, StringComparison.OrdinalIgnoreCase)
            && string.Equals(calea, caleAsteptata, StringComparison.OrdinalIgnoreCase);
    }
}
