using System.Security.Claims;
using GreenLoot.Application.Auth;

namespace GreenLoot.Api.Extensions;


public static class ClaimsPrincipalExtensions
{
   
    public static Guid UtilizatorId(this ClaimsPrincipal user)
    {
        var id = user.FindFirstValue(ClaimeToken.Id)
            ?? throw new InvalidOperationException("Token-ul nu conține id-ul utilizatorului.");
        return Guid.Parse(id);
    }
}
