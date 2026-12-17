namespace GreenLoot.Infrastructure.Identity;

// Setările tokenului
public class JwtOptions
{
    public const string Sectiune = "Jwt";

    public string Issuer { get; set; } = "";
    public string Audience { get; set; } = "";

    // cheia de semnare (HMAC-SHA256): la pornire se cere minimum 64 de caractere (ValidareCheieJwt),
    // iar în repository nu există nicio valoare implicită
    public string Cheie { get; set; } = "";

    public int ExpiraOre { get; set; } = 8;
}
