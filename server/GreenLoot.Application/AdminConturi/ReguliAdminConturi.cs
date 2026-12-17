using System.ComponentModel.DataAnnotations;
using System.Globalization;
using GreenLoot.Application.Auth;
using GreenLoot.Application.Common;
using GreenLoot.Application.Moderare;
using GreenLoot.Domain.Enums;

namespace GreenLoot.Application.AdminConturi;

// Regulile administrării conturilor, ca funcții pure: verifică datele din cereri și starea unui cont (ContAdmin)
// și nu ating baza de date. Citirea contului, jurnalul și notificările sunt în AdminConturiService.
public static class ReguliAdminConturi
{
    public const string ContNegasit = "Contul nu a fost găsit.";

    // ---------- lista ----------
    public const int PagMinima = 1;
    public const int PePaginaMinima = 1;
    public const int PePaginaMaxima = 100;
    public const int PePaginaImplicita = 20;
    public const int LungimeCautareMaxima = 100;

    // verifică cererea listei și întoarce filtrul curățat. Orice valoare care nu se potrivește dă 400 cu eroarea
    // pe câmpul ei (EroareRegulaAfaceri); câmpurile lipsă primesc valoarea implicită
    public static FiltruConturi ValideazaLista(ListaUtilizatoriRequest cerere)
    {
        var erori = new Dictionary<string, string[]>();
        var cautare = cerere.Cautare?.Trim();

        if (cautare?.Length > LungimeCautareMaxima)
        {
            erori[nameof(ListaUtilizatoriRequest.Cautare)] =
                [$"Căutarea poate avea cel mult {LungimeCautareMaxima} de caractere."];
        }

        var pag = Numar(cerere.Pag, PagMinima, int.MaxValue, PagMinima,
            nameof(ListaUtilizatoriRequest.Pag), "Pagina", erori);
        var pePagina = Numar(cerere.PePagina, PePaginaMinima, PePaginaMaxima, PePaginaImplicita,
            nameof(ListaUtilizatoriRequest.PePagina), "Numărul de conturi pe pagină", erori);
        var rol = NumeEnum<RolUtilizator>(cerere.Rol, nameof(ListaUtilizatoriRequest.Rol), "Rolul", erori);
        var status = NumeEnum<StatusUtilizator>(cerere.Status, nameof(ListaUtilizatoriRequest.Status), "Starea", erori);

        if (erori.Count > 0)
        {
            throw DateInvalide(erori);
        }

        return new FiltruConturi(cautare is { Length: > 0 } ? cautare : null, pag, pePagina, rol, status);
    }

    // un număr din query string: lipsă înseamnă valoarea implicită, iar un text care nu e număr întreg sau un
    // număr în afara limitelor dă eroare pe câmpul lui
    private static int Numar(string? text, int minim, int maxim, int implicita, string camp, string eticheta,
        Dictionary<string, string[]> erori)
    {
        text = text?.Trim();
        if (string.IsNullOrEmpty(text))
        {
            return implicita;
        }

        if (!int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var numar))
        {
            erori[camp] = [$"{eticheta} trebuie să fie un număr întreg."];
        }
        else if (numar < minim || numar > maxim)
        {
            erori[camp] = [maxim == int.MaxValue
                ? $"{eticheta} trebuie să fie de cel puțin {minim}."
                : $"{eticheta} trebuie să fie între {minim} și {maxim}."];
        }

        return numar;
    }

    // numele unui membru al enumului, indiferent de majuscule; orice alt text e refuzat (și un număr, chiar dacă
    // ar fi valoarea unui membru)
    private static T? NumeEnum<T>(string? text, string camp, string eticheta, Dictionary<string, string[]> erori)
        where T : struct, Enum
    {
        text = text?.Trim();
        if (string.IsNullOrEmpty(text))
        {
            return null;
        }

        var nume = Enum.GetNames<T>().FirstOrDefault(n => string.Equals(n, text, StringComparison.OrdinalIgnoreCase));
        if (nume is not null)
        {
            return Enum.Parse<T>(nume);
        }

        erori[camp] = [$"{eticheta} poate fi una dintre: {string.Join(", ", Enum.GetNames<T>())}."];
        return null;
    }

    // ---------- deciziile asupra unui cont ----------
    // toate întorc null când decizia e cu putință, altfel motivul refuzului: cont negăsit (404) sau stare din
    // care decizia nu se mai poate lua (409)

    // suspendarea: orice cont activ în afară de SISTEM și de contul administratorului însuși
    public static RezultatModerare? VerificaSuspendarea(ContAdmin? cont, Guid adminId)
    {
        if (cont is null)
        {
            return RezultatModerare.Negasit(ContNegasit);
        }

        if (cont.Rol == RolUtilizator.SISTEM)
        {
            return RezultatModerare.Conflict("Contul SISTEM nu poate fi suspendat.");
        }

        if (cont.Id == adminId)
        {
            return RezultatModerare.Conflict("Nu îți poți suspenda propriul cont.");
        }

        return cont.Status switch
        {
            StatusUtilizator.ACTIV => null,
            StatusUtilizator.SUSPENDAT => RezultatModerare.Conflict("Contul este deja suspendat."),
            _ => RezultatModerare.Conflict("Contul este șters și nu mai poate fi suspendat.")
        };
    }

    // reactivarea: numai un cont suspendat
    public static RezultatModerare? VerificaReactivarea(ContAdmin? cont) => cont?.Status switch
    {
        null => RezultatModerare.Negasit(ContNegasit),
        StatusUtilizator.SUSPENDAT => null,
        _ => RezultatModerare.Conflict("Doar un cont suspendat poate fi reactivat.")
    };

    // deblocarea: numai cât timp termenul de blocare e în viitor (tot așa hotărăște și BlocareCont.EsteBlocat)
    public static RezultatModerare? VerificaDeblocarea(ContAdmin? cont, DateTimeOffset acum)
    {
        if (cont is null)
        {
            return RezultatModerare.Negasit(ContNegasit);
        }

        return cont.BlocatPanaLa is { } sfarsit && sfarsit > acum
            ? null
            : RezultatModerare.Conflict("Contul nu este blocat.");
    }

    // resetarea parolei de administrator: orice cont în afară de SISTEM și de contul administratorului însuși
    public static RezultatModerare? VerificaResetareaParolei(ContAdmin? cont, Guid adminId)
    {
        if (cont is null)
        {
            return RezultatModerare.Negasit(ContNegasit);
        }

        if (cont.Rol == RolUtilizator.SISTEM)
        {
            return RezultatModerare.Conflict("Contul SISTEM nu are parolă și nu primește una.");
        }

        return cont.Id == adminId
            ? RezultatModerare.Conflict("Parola propriului cont o schimbi din pagina Contul meu.")
            : null;
    }

    // ---------- textele din cereri ----------
    public const int LungimeMaximaNume = 60;      // ca la înregistrare
    public const int LungimeMaximaEmail = 256;
    public const int LungimeMaximaMotiv = 500;

    // un text obligatoriu, de la un caracter la un maxim, după scoaterea spațiilor de la capete: null când e în
    // regulă, altfel mesajul pentru câmpul lui
    public static string? EroareText(string? text, string eticheta, int maxim)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return $"{eticheta} este obligatoriu.";
        }

        return text.Trim().Length > maxim ? $"{eticheta} poate avea cel mult {maxim} de caractere." : null;
    }

    // e-mailul unui cont nou, ca la înregistrare: obligatoriu, cel mult 256 de caractere și bine formatat
    public static string? EroareEmail(string? email)
    {
        var text = email?.Trim() ?? "";

        if (text.Length == 0)
        {
            return "E-mailul este obligatoriu.";
        }

        if (text.Length > LungimeMaximaEmail)
        {
            return $"E-mailul poate avea cel mult {LungimeMaximaEmail} de caractere.";
        }

        return new EmailAddressAttribute().IsValid(text) ? null : "E-mailul nu este valid.";
    }

    // motivul suspendării e obligatoriu (1 până la 500 de caractere); spațiile singure nu sunt un motiv
    public static void ValideazaMotivul(string? motiv)
    {
        if (EroareText(motiv, "Motivul suspendării", LungimeMaximaMotiv) is { } eroare)
        {
            throw DateInvalide(new Dictionary<string, string[]> { [nameof(SuspendareRequest.Motiv)] = [eroare] });
        }
    }

    // câmpurile noului administrator care se verifică fără baza de date: numele, prenumele, e-mailul și forma
    // id-ului orașului, cu mesajele de la înregistrare. Orașul și unicitatea e-mailului se caută în serviciu
    public static Dictionary<string, string[]> EroriAdministrator(CreareAdministratorRequest cerere)
    {
        var erori = new Dictionary<string, string[]>();

        Adauga(erori, nameof(CreareAdministratorRequest.Nume), EroareText(cerere.Nume, "Numele", LungimeMaximaNume));
        Adauga(erori, nameof(CreareAdministratorRequest.Prenume),
            EroareText(cerere.Prenume, "Prenumele", LungimeMaximaNume));
        Adauga(erori, nameof(CreareAdministratorRequest.Email), EroareEmail(cerere.Email));

        if (cerere.OrasId <= 0)
        {
            erori[nameof(CreareAdministratorRequest.OrasId)] = ["Alege orașul de reședință."];
        }

        return erori;
    }

    // o valoare invalidă a unor câmpuri din cerere: 400, cu mesajele pe câmpurile lor
    public static EroareRegulaAfaceri DateInvalide(IDictionary<string, string[]> erori) =>
        EroareRegulaAfaceri.Invalid("Datele introduse nu sunt valide.", erori);

    private static void Adauga(Dictionary<string, string[]> erori, string camp, string? eroare)
    {
        if (eroare is not null)
        {
            erori[camp] = [eroare];
        }
    }
}
