using System.Security.Claims;
using GreenLoot.Application.Auth;
using GreenLoot.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GreenLoot.Api.Middleware;

// Verificarea contului la fiecare cerere autentificată către un endpoint cu [Authorize]:
// rolul din token trebuie să fie același cu rolul curent al contului din baza de date, ștampa din
// token trebuie să fie cea a contului, iar contul nu are voie să fie SUSPENDAT sau STERS. Rolul,
// starea și ștampa se recitesc cel mult o dată la 30 de secunde pe utilizator
// (IStareContActuala); un token rămas de la înainte de suspendare, de la schimbarea rolului sau
// de la o schimbare de parolă primește 401, ca utilizatorul să se autentifice din nou.
// Un cont a cărui parolă a fost generată de administrator (ștampa cu prefixul din StampaCont) primește
// 403 pe orice altă cale autorizată în afară de pagina contului, de schimbarea parolei și de notificări,
// până își schimbă parola.
public class StareContMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context)
    {
        if (context.User.Identity?.IsAuthenticated == true && CereAutorizare(context))
        {
            // serviciul se cere abia aici, ca cererile anonime să nu construiască un DbContext
            var stari = context.RequestServices.GetRequiredService<IStareContActuala>();
            var stare = await StareaContuluiAsync(context, stari);

            // cont dispărut, suspendat sau șters, ori token cu rolul de dinaintea schimbării sau cu o ștampă
            // care nu mai e a contului (emis înaintea schimbării sau resetării parolei, ori fără ștampă)
            var respins = stare is null
                || stare.Status is StatusUtilizator.SUSPENDAT or StatusUtilizator.STERS
                || !string.Equals(stare.Rol.ToString(), context.User.FindFirstValue(ClaimeToken.Rol), StringComparison.Ordinal)
                || !StampaCont.Corespunde(context.User.FindFirstValue(ClaimeToken.Stamp), stare.Stampa);

            if (respins)
            {
                await RespingeAsync(context);
                return;
            }

            // parolă generată de administrator și neeschimbată: trec numai pagina contului, schimbarea parolei
            // și notificările (StampaCont); celelalte căi autorizate primesc 403 cu marcajul după care îl
            // recunoaște clientul. Căile anonime nu ajung aici (CereAutorizare). Starea nu e null aici: altfel
            // contul ar fi fost respins mai sus
            if (StampaCont.CereSchimbareaParolei(stare!.Stampa)
                && !StampaCont.TreceCuParolaDeSchimbat(context.Request.Path.Value, context.Request.Method))
            {
                await RespingeCuParolaDeSchimbatAsync(context);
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

    // ca răspunsul pentru un cont blocat (HandlereErori.HandlerContBlocat): ProblemDetails cu mesajul propriu
    // și în title, și în detail. Marcajul e câmpul prin care clientul deosebește refuzul ăsta de o lipsă de drept
    private static async Task RespingeCuParolaDeSchimbatAsync(HttpContext context)
    {
        context.Response.StatusCode = StatusCodes.Status403Forbidden;
        await context.Response.WriteAsJsonAsync(new ProblemDetails
        {
            Status = StatusCodes.Status403Forbidden,
            Title = StampaCont.MesajParolaDeSchimbat,
            Detail = StampaCont.MesajParolaDeSchimbat,
            Extensions = { [StampaCont.CampMarcaj] = StampaCont.MarcajParolaDeSchimbat }
        });
    }
}
