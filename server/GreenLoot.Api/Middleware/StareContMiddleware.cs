using System.Security.Claims;
using GreenLoot.Application.Auth;
using GreenLoot.Domain.Enums;
using GreenLoot.Infrastructure.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLoot.Api.Middleware;

// Verificarea contului la fiecare cerere autentificată către un endpoint cu [Authorize]:
// rolul din token trebuie să fie același cu rolul curent al contului din baza de date, iar contul
// nu are voie să fie SUSPENDAT sau STERS. Rolul și starea se recitesc cel mult o dată la 30 de
// secunde pe utilizator (IStareContActuala); un token rămas de la înainte de suspendare sau de
// la schimbarea rolului primește 401, ca utilizatorul să se autentifice din nou.
public class StareContMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context)
    {
        if (context.User.Identity?.IsAuthenticated == true && CereAutorizare(context))
        {
            // serviciul se cere abia aici, ca cererile anonime să nu construiască un DbContext
            var stari = context.RequestServices.GetRequiredService<IStareContActuala>();
            var stare = await StareaContuluiAsync(context, stari);

            // cont dispărut, suspendat sau șters, ori token cu rolul de dinainte de schimbare
            var respins = stare is null
                || stare.Status is StatusUtilizator.SUSPENDAT or StatusUtilizator.STERS
                || !string.Equals(stare.Rol.ToString(), context.User.FindFirstValue(ClaimeToken.Rol), StringComparison.Ordinal);

            if (respins)
            {
                await RespingeAsync(context);
                return;
            }
        }

        await next(context);
    }

    // rolul și starea curente ale contului din token; null când tokenul nu are un id de utilizator
    // valid sau contul a dispărut din baza de date
    private static async Task<StareCont?> StareaContuluiAsync(HttpContext context, IStareContActuala stari)
    {
        var idText = context.User.FindFirstValue(ClaimeToken.Id);

        if (!Guid.TryParse(idText, out var id))
        {
            return null;
        }

        return await stari.ActualaAsync(id, context.RequestAborted);
    }

    // doar endpoint-urile care cer autentificare; cele anonime rămân accesibile și cu un token vechi
    private static bool CereAutorizare(HttpContext context)
    {
        var endpoint = context.GetEndpoint();

        return endpoint is not null
            && endpoint.Metadata.GetMetadata<IAuthorizeData>() is not null
            && endpoint.Metadata.GetMetadata<IAllowAnonymous>() is null;
    }

    private static async Task RespingeAsync(HttpContext context)
    {
        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
        context.Response.Headers.WWWAuthenticate = "Bearer";
        await context.Response.WriteAsJsonAsync(new ProblemDetails
        {
            Status = StatusCodes.Status401Unauthorized,
            Title = "Unauthorized",
            Detail = "Contul nu mai este valabil sau rolul lui s-a schimbat. Autentifică-te din nou."
        });
    }
}
