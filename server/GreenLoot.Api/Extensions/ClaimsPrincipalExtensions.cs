using System.Security.Claims;
using GreenLoot.Application.Auth;

namespace GreenLoot.Api.Extensions;

// Datele utilizatorului logat, citite din token, pentru controllere
public static class ClaimsPrincipalExtensions
{
    // id utilizator (= id-ul profilului de voluntar / coordonator)
    public static Guid UtilizatorId(this ClaimsPrincipal user)
    {
        var id = user.FindFirstValue(ClaimeToken.Id)
            ?? throw new InvalidOperationException("Token-ul nu conține id-ul utilizatorului.");
        return Guid.Parse(id);
    }
}
