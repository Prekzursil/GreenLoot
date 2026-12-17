using GreenLoot.Domain.Enums;

namespace GreenLoot.Application.Auth;

// Rolul, starea și ștampa curentă ale unui cont.
// Token-ul JWT reține rolul și ștampa de la emitere, deci după suspendarea unui cont, după
// schimbarea rolului lui sau după o schimbare de parolă token-ul vechi nu mai trebuie
// acceptat (vezi StareContMiddleware).
// Stampa e opțională (null) la construcții, ca să rămână valabile cele cu două argumente.
public record StareCont(RolUtilizator Rol, StatusUtilizator Status, string? Stampa = null)
{
    // starea contului de după o schimbare făcută de el însuși (parola nouă): rolul, starea și ștampa contului
    // pe care îl dă serviciul care a făcut schimbarea, cu care se emite și tokenul proaspăt
    public static StareCont Din(ContUtilizator cont) => new(cont.Rol, cont.Status, cont.Stampa);
}

public interface IStareContActuala
{
    // null când contul nu mai există; valoarea se ține în cache 30 de secunde pe utilizator
    Task<StareCont?> ActualaAsync(Guid id, CancellationToken ct = default);

    // șterge starea contului din cache, după o schimbare făcută de administrator (suspendare, reactivare,
    // resetarea parolei): următoarea cerere a contului o citește din baza de date, fără să mai aștepte
    void Invalidateaza(Guid id);

    // scrie în cache starea dată a contului, cu aceeași cheie și aceeași valabilitate ca o stare citită. Se
    // folosește îndată după o schimbare făcută de contul însuși (parola nouă), cu starea contului de după
    // schimbare: de la răspuns înainte intrarea ține ștampa din el, deci tokenul proaspăt trece, iar cele
    // emise înainte nu. Spre deosebire de o simplă ștergere, o citire pornită înainte de schimbare și
    // terminată după ea nu mai poate pune starea veche înapoi
    void Scrie(Guid id, StareCont stare);
}
