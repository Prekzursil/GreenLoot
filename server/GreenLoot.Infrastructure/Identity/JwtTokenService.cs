using System.Text;
using GreenLoot.Application.Auth;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace GreenLoot.Infrastructure.Identity;

// Generează tokenul JWT cu id-ul, emailul și rolul utilizatorului și, când contul are o ștampă de securitate,
// și cu ea
// Rolul vine din coloana rol a utilizatorului, nu din tabelele de roluri ale Identity
public class JwtTokenService : IJwtTokenService
{
    private readonly JwtOptions _optiuni;

    public JwtTokenService(IOptions<JwtOptions> optiuni)
    {
        _optiuni = optiuni.Value;
    }

    public TokenGenerat Genereaza(ContUtilizator cont)
    {
        var expiraLa = DateTime.UtcNow.AddHours(_optiuni.ExpiraOre);
        var cheie = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_optiuni.Cheie));

        // și ștampa contului (StampaCont), cât timp are una: după o schimbare sau o resetare de parolă ea nu mai
        // e aceeași, deci tokenurile emise înainte nu mai sunt primite (StareContMiddleware)
        var claims = new Dictionary<string, object>
        {
            [ClaimeToken.Id] = cont.Id.ToString(),
            [ClaimeToken.Email] = cont.Email,
            [ClaimeToken.Rol] = cont.Rol.ToString()
        };

        if (!string.IsNullOrEmpty(cont.Stampa))
        {
            claims[ClaimeToken.Stamp] = cont.Stampa;
        }

        var descriere = new SecurityTokenDescriptor
        {
            Issuer = _optiuni.Issuer,
            Audience = _optiuni.Audience,
            Expires = expiraLa,
            Claims = claims,
            SigningCredentials = new SigningCredentials(cheie, SecurityAlgorithms.HmacSha256)
        };

        var token = new JsonWebTokenHandler().CreateToken(descriere);
        return new TokenGenerat(token, expiraLa);
    }
}
