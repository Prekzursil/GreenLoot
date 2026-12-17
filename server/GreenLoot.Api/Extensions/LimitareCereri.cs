using System.Net;
using System.Net.Sockets;
using System.Text.RegularExpressions;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace GreenLoot.Api.Extensions;

// Setările limitelor de cereri (secțiunea RateLimit): câte cereri pe minut și pe client.
public sealed class RateLimitOptions
{
    public const string Sectiune = "RateLimit";

    // 0 dezactivează limita respectivă
    public int AutentificarePeMinut { get; set; } = 30;
    public int InregistrarePeMinut { get; set; } = 10;
    public int CerereCoordonatorPeMinut { get; set; } = 10;
    public int AnunturiPeMinut { get; set; } = 10;
}

// Limitarea cererilor la endpoint-urile la care fiecare apel are un cost: autentificarea (o verificare
// de hash de parolă; îngreunează ghicirea parolelor), înregistrarea și cererea de cont de coordonator
// (generare de hash), anunțul la o acțiune (câte un rând de notificare pentru fiecare voluntar înscris).
// Fereastră fixă de un minut, pe adresa clientului; cererile peste limită primesc 429. Restul
// endpoint-urilor nu au limită.
public static class LimitareCereri
{
    private const string CaleAutentificare = "/api/auth/autentificare";
    private const string CaleInregistrare = "/api/auth/inregistrare";
    private const string CaleCerereCoordonator = "/api/cereri-coordonator";

    // anunțul la o acțiune are id-ul în cale (/api/actiuni/{id}/anunt), deci calea nu se poate compara exact
    private static readonly Regex CaleAnunt =
        new(@"^/api/actiuni/[^/]+/anunt/?$", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly TimeSpan Fereastra = TimeSpan.FromMinutes(1);

    public static IServiceCollection AddLimitareCereri(this IServiceCollection services, IConfiguration configuratie)
    {
        var limite = configuratie.GetSection(RateLimitOptions.Sectiune).Get<RateLimitOptions>()
            ?? new RateLimitOptions();

        return services.AddRateLimiter(optiuni =>
        {
            optiuni.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

            // o cerere refuzată primește un ProblemDetails cu un mesaj scurt (clientul îl afișează din detail)
            optiuni.OnRejected = async (context, ct) =>
            {
                var raspuns = context.HttpContext.Response;
                raspuns.Headers.RetryAfter = ((int)Fereastra.TotalSeconds).ToString();
                await raspuns.WriteAsJsonAsync(new ProblemDetails
                {
                    Status = StatusCodes.Status429TooManyRequests,
                    Title = "Prea multe cereri",
                    Detail = "Prea multe cereri. Reîncearcă peste un minut."
                }, ct);
            };

            optiuni.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(context =>
            {
                var client = AdresaClient(context);

                if (EsteCalea(context.Request.Path, CaleAutentificare))
                {
                    return FereastraFixa("autentificare", client, limite.AutentificarePeMinut);
                }

                if (EsteCalea(context.Request.Path, CaleInregistrare))
                {
                    return FereastraFixa("inregistrare", client, limite.InregistrarePeMinut);
                }

                if (EsteCalea(context.Request.Path, CaleCerereCoordonator))
                {
                    return FereastraFixa("cerere-coordonator", client, limite.CerereCoordonatorPeMinut);
                }

                if (CaleAnunt.IsMatch(context.Request.Path.Value ?? ""))
                {
                    return FereastraFixa("anunturi", client, limite.AnunturiPeMinut);
                }

                // restul endpoint-urilor nu au limită
                return RateLimitPartition.GetNoLimiter("fara-limita");
            });
        });
    }

    // Adresa clientului așa cum o vede aplicația, adică după procesarea antetelor X-Forwarded-For
    // (altfel toate cererile venite prin proxy au adresa proxy-ului și împart aceeași limită).
    // La IPv6 se ia prefixul /64: un abonat primește de regulă un /64 întreg, deci altfel i-ar ajunge
    // să schimbe adresa la fiecare cerere pentru o limită nouă.
    private static string AdresaClient(HttpContext context)
    {
        var adresa = context.Connection.RemoteIpAddress;
        if (adresa is null)
        {
            return "necunoscut";
        }

        if (adresa.IsIPv4MappedToIPv6)
        {
            return adresa.MapToIPv4().ToString();
        }

        if (adresa.AddressFamily == AddressFamily.InterNetworkV6)
        {
            var octeti = adresa.GetAddressBytes();
            Array.Clear(octeti, 8, 8);
            return new IPAddress(octeti).ToString();
        }

        return adresa.ToString();
    }

    // calea se compară fără bara finală și fără diferență între majuscule și minuscule,
    // la fel ca la rutare
    private static bool EsteCalea(PathString cale, string caleAsteptata) =>
        string.Equals(cale.Value?.TrimEnd('/'), caleAsteptata, StringComparison.OrdinalIgnoreCase);

    private static RateLimitPartition<string> FereastraFixa(string nume, string client, int cereriPeMinut) =>
        cereriPeMinut > 0
            ? RateLimitPartition.GetFixedWindowLimiter($"{nume}:{client}", _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = cereriPeMinut,
                Window = Fereastra,
                QueueLimit = 0
            })
            : RateLimitPartition.GetNoLimiter(nume);
}
