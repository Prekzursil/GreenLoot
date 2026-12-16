namespace GreenLoot.Application.Common;

// O regulă de afaceri încălcată: tranziție invalidă, conflict sau date invalide.
// Mesajul e pentru utilizator (în română); handlerul global din API îl pune în ProblemDetails.detail
// și răspunde cu statusul din StatusCode. Se aruncă din servicii în locul unui rezultat ad-hoc.
public class EroareRegulaAfaceri(string mesaj, int statusCode = 409) : Exception(mesaj)
{
    // 409 la conflict (implicit), 400 la date invalide, 403 la lipsă de drept, 404 la negăsit, 429 la prea multe cereri
    public int StatusCode { get; } = statusCode;

    // același status, sub numele românesc
    public int StatusHttp => StatusCode;

    // cât trebuie așteptat înainte de o nouă încercare la statusul 429; ajunge în antetul Retry-After
    public TimeSpan? ReincearcaDupa { get; init; }

    public static EroareRegulaAfaceri Invalid(string mesaj) => new(mesaj, 400);
    public static EroareRegulaAfaceri Conflict(string mesaj) => new(mesaj, 409);
    public static EroareRegulaAfaceri Interzis(string mesaj) => new(mesaj, 403);
    public static EroareRegulaAfaceri Negasit(string mesaj) => new(mesaj, 404);
    public static EroareRegulaAfaceri PreaMulteCereri(string mesaj) => new(mesaj, 429);
    public static EroareRegulaAfaceri PreaMulteCereri(string mesaj, TimeSpan reincearcaDupa) =>
        new(mesaj, 429) { ReincearcaDupa = reincearcaDupa };
}
