using System.Security.Cryptography;
using System.Text;
using GreenLoot.Infrastructure.Identity;

namespace GreenLoot.Api.Extensions;

// Citirea și validarea cheii de semnare a token-urilor JWT.
// Cheia nu mai este în appsettings.Development.json (acolo a fost publică, în repository-ul
// GitHub), ci vine din user secrets sau din variabila de mediu Jwt__Cheie.
public static class ValidareCheieJwt
{
    // HS256 are nevoie de o cheie de cel puțin 256 de biți; 64 de caractere sunt minimul acceptat
    public const int LungimeMinima = 64;

    // Amprenta SHA-256 (hex, majuscule) a cheii care a fost trimisă în repository (commit 24f7b65)
    // și este deci cunoscută de oricine: orice token semnat cu ea poate fi falsificat offline,
    // de aceea pornirea cu ea este refuzată. Valoarea cheii nu se scrie în cod, ca scanerele de
    // secrete să nu o găsească din nou în repository; se compară doar amprenta.
    private const string AmprentaCheiePublicata =
        "61724B237A253035C3EB7CDABCC701FA46062D77406C1536CEB497563D9B266E";

    private const string IndicatieSetare =
        "Seteaz-o cu: dotnet user-secrets set \"Jwt:Cheie\" \"<cheie>\" --project GreenLoot.Api "
        + "sau prin variabila de mediu Jwt__Cheie.";

    public static JwtOptions Citeste(IConfiguration configuratie)
    {
        var sectiune = configuratie.GetSection(JwtOptions.Sectiune);
        var jwt = sectiune.Get<JwtOptions>() ?? new JwtOptions();

        if (string.IsNullOrWhiteSpace(jwt.Cheie) || jwt.Cheie.Length < LungimeMinima)
        {
            throw new InvalidOperationException(
                $"Lipsește Jwt:Cheie sau are mai puțin de {LungimeMinima} caractere. {IndicatieSetare}");
        }

        var amprenta = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(jwt.Cheie)));
        if (string.Equals(amprenta, AmprentaCheiePublicata, StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                $"Jwt:Cheie este cheia veche, făcută publică în repository; generează una nouă. {IndicatieSetare}");
        }

        return jwt;
    }
}
