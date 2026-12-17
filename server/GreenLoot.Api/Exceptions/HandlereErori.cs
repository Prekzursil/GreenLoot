using GreenLoot.Api.Extensions;
using GreenLoot.Application.Common;
using GreenLoot.Infrastructure.Identity;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GreenLoot.Api.Exceptions;

// Handler-ele globale de excepții (se înregistrează cu AddExceptionHandler, în ordinea de aici,
// și se activează cu UseExceptionHandler): pentru cererile către API răspunsul de eroare este
// mereu ProblemDetails JSON, fără stivă de apeluri în afara dezvoltării.

// scrie un răspuns ProblemDetails cu statusul și mesajul date. Când titlul lipsește, el rămâne
// cel standard al statusului („Conflict”, „Internal Server Error”); la erorile cu mesaj propriu
// mesajul apare și în title (contractul erorilor), și în detail (ce citesc controllerele și clientul).
// Când regula ține și erori pe câmpuri, răspunsul le are în „errors”, ca la validarea unui formular
internal static class ProblemaApi
{
    public static async ValueTask<bool> ScrieAsync(
        IProblemDetailsService probleme,
        HttpContext httpContext,
        Exception exception,
        int status,
        string? titlu,
        string mesaj,
        IDictionary<string, string[]>? erori = null)
    {
        httpContext.Response.StatusCode = status;

        ProblemDetails detalii = erori is null
            ? new ProblemDetails { Status = status, Title = titlu, Detail = mesaj }
            : new ValidationProblemDetails(erori) { Status = status, Title = titlu, Detail = mesaj };

        return await probleme.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            Exception = exception,
            ProblemDetails = detalii
        });
    }
}

// o regulă de afaceri încălcată: răspunde cu statusul regulii și cu mesajul ei. La 429 regulile care știu
// cât trebuie așteptat spun asta și prin Retry-After, ca limita pe adresă de proveniență; la 400 cu erori
// pe câmpuri (EroareRegulaAfaceri.Erori) răspunsul le are în „errors”
public sealed class HandlerEroareReguliAfaceri(IProblemDetailsService probleme) : IExceptionHandler
{
    public ValueTask<bool> TryHandleAsync(
        HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        if (exception is not EroareRegulaAfaceri eroare)
        {
            return ValueTask.FromResult(false);
        }

        if (eroare.StatusCode == StatusCodes.Status429TooManyRequests && eroare.ReincearcaDupa is { } asteptare)
        {
            httpContext.Response.Headers.RetryAfter = Math.Max(1, (int)Math.Ceiling(asteptare.TotalSeconds)).ToString();
        }

        return ProblemaApi.ScrieAsync(probleme, httpContext, exception, eroare.StatusCode, eroare.Message, eroare.Message,
            eroare.Erori);
    }
}

// cont blocat temporar după prea multe parole greșite la autentificare: 423 (Locked) cu mesajul
public sealed class HandlerContBlocat(IProblemDetailsService probleme) : IExceptionHandler
{
    public ValueTask<bool> TryHandleAsync(
        HttpContext httpContext, Exception exception, CancellationToken cancellationToken) =>
        exception is ContBlocatException eroare
            ? ProblemaApi.ScrieAsync(probleme, httpContext, exception, StatusCodes.Status423Locked, eroare.Message, eroare.Message)
            : ValueTask.FromResult(false);
}

// conflict la salvarea în baza de date (cheie unică, linie modificată sau ștearsă între timp):
// 409 cu un mesaj general, fără detaliile bazei de date
public sealed class HandlerConflictDate(
    IProblemDetailsService probleme,
    ILogger<HandlerConflictDate> log) : IExceptionHandler
{
    private const string Mesaj = "Datele au fost modificate între timp de altă cerere. Reîncarcă pagina și încearcă din nou.";

    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        if (exception is not DbUpdateException)
        {
            return false;
        }

        log.LogWarning(exception, "Conflict la salvarea în baza de date");
        return await ProblemaApi.ScrieAsync(probleme, httpContext, exception,
            StatusCodes.Status409Conflict, null, Mesaj);
    }
}

// o cerere pe care serverul o refuză la citire (corp prea mare, cerere formatată greșit): se
// răspunde cu statusul propus de server (413, 400) și un mesaj general, nu cu 500
public sealed class HandlerCerereRefuzata(IProblemDetailsService probleme) : IExceptionHandler
{
    public ValueTask<bool> TryHandleAsync(
        HttpContext httpContext, Exception exception, CancellationToken cancellationToken) =>
        exception is BadHttpRequestException eroare
            ? ProblemaApi.ScrieAsync(probleme, httpContext, exception, eroare.StatusCode, null, Mesaj(eroare.StatusCode))
            : ValueTask.FromResult(false);

    private static string Mesaj(int status) => status == StatusCodes.Status413PayloadTooLarge
        ? "Cererea este prea mare."
        : "Cererea nu poate fi citită.";
}

// orice altă excepție netratată: 500 ProblemDetails general, fără detalii despre eroare.
// Doar în Development și cu documentația API deschisă (Api:Documentatie) excepția mai ajunge
// la pagina de excepții pentru dezvoltatori, care arată stiva de apeluri.
public sealed class HandlerEroareGenerica(
    IProblemDetailsService probleme,
    ILogger<HandlerEroareGenerica> log,
    IHostEnvironment mediu,
    IConfiguration configuratie) : IExceptionHandler
{
    private const string Mesaj = "A apărut o eroare pe server. Încearcă din nou.";

    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        // calea cererii (fără query string) e de ajuns pentru identificarea locului din jurnal
        log.LogError(exception, "Excepție netratată la {Metoda} {Cale}",
            httpContext.Request.Method, httpContext.Request.Path);

        if (mediu.IsDevelopment() && SetariPlatforma.DocumentatieApi(configuratie, mediu))
        {
            return false;
        }

        return await ProblemaApi.ScrieAsync(probleme, httpContext, exception,
            StatusCodes.Status500InternalServerError, null, Mesaj);
    }
}
