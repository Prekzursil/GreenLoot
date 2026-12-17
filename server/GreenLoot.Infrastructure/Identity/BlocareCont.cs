using GreenLoot.Domain.Enums;

namespace GreenLoot.Infrastructure.Identity;

// Blocarea contului la autentificare după prea multe parole greșite.
// Numărătoarea și termenul de blocare sunt coloanele Identity ale contului (access_failed_count
// și lockout_end), scrise de IncercariAutentificare; setările vin din configurație.
public static class BlocareCont
{
    public const string CheieIncercari = "Auth:BlocajIncercari";
    public const string CheieMinute = "Auth:BlocajMinute";

    // după 5 parole greșite consecutive, contul se blochează 10 minute
    public const int IncercariImplicite = 5;
    public const int MinuteImplicite = 10;

    // un cont este blocat cât timp lockout_end e în viitor. Nu se folosește
    // UserManager.IsLockedOutAsync, pentru că acela mai cere și coloana lockout_enabled, care
    // rămâne nesetată la conturile create direct prin UserManager (de exemplu datele demo);
    // așa toate conturile se blochează la fel, doar după încercări eșuate.
    public static bool EsteBlocat(ApplicationUser cont) =>
        cont.LockoutEnd is { } sfarsit && sfarsit > DateTimeOffset.UtcNow;

    public static string MesajBlocat(ApplicationUser cont) => MesajBlocat(cont.LockoutEnd);

    public static string MesajBlocat(DateTimeOffset? blocatPanaLa)
    {
        var ramase = blocatPanaLa is { } sfarsit
            ? (int)Math.Ceiling((sfarsit - DateTimeOffset.UtcNow).TotalMinutes)
            : 0;

        return $"Contul este blocat temporar, după prea multe încercări eșuate. Reîncearcă în maximum {ramase} min.";
    }
}

// aruncat de verificarea credențialelor când contul e blocat; API-ul îl transformă într-un
// răspuns 423 cu mesajul de aici (vezi HandlereErori)
public sealed class ContBlocatException(string mesaj) : Exception(mesaj);
