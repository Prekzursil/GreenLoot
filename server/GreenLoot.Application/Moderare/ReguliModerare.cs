using GreenLoot.Application.AdminConturi;
using GreenLoot.Application.Auth;
using GreenLoot.Domain.Entities;
using GreenLoot.Domain.Enums;

namespace GreenLoot.Application.Moderare;

// Regulile retragerii unei acțiuni publicate și ale permisiunii de a publica direct (raport, CF-A02), ca funcții
// pure: hotărăsc pe starea unei acțiuni sau a unui profil și pe datele din cerere, fără bază de date. Citirile cu
// blocaj, jurnalul și notificările sunt în ModerareService. Regula de text a motivului e cea de la conturi.
public static class ReguliModerare
{
    // ---------- retragerea unei acțiuni publicate (POST api/admin/actiuni/{id}/retragere) ----------

    // orice acțiune aprobată care nu a început poate fi retrasă, inclusiv una a unui coordonator suspendat între timp
    public static RezultatModerare? VerificaRetragerea(Actiune? actiune, DateTime acum)
    {
        if (actiune is null)
        {
            return RezultatModerare.Negasit("Acțiunea nu a fost găsită.");
        }

        if (actiune.Status != StatusActiune.APROBATA)
        {
            return RezultatModerare.Conflict("Doar o acțiune aprobată poate fi retrasă.");
        }

        return actiune.Inceput <= acum
            ? RezultatModerare.Conflict("Acțiunea a început deja și nu mai poate fi retrasă.")
            : null;
    }

    // motivul retragerii e obligatoriu, de la un caracter la 500, după scoaterea spațiilor de la capete; spațiile
    // singure nu sunt un motiv. Refuzul e 400, cu eroarea pe câmpul lui
    public static void VerificaMotivulRetragerii(string? motiv)
    {
        if (ReguliAdminConturi.EroareText(motiv, "Motivul retragerii", ReguliAdminConturi.LungimeMaximaMotiv) is { } eroare)
        {
            throw ReguliAdminConturi.DateInvalide(
                new Dictionary<string, string[]> { [nameof(RetragereRequest.Motiv)] = [eroare] });
        }
    }

    // ce lasă în urmă retragerea, din faptele ei: câte înscrieri s-au anulat, dacă acțiunea fusese publicată direct și
    // dacă prin retragere i se ia coordonatorului permisiunea de a publica direct, ceea ce se întâmplă numai la o
    // acțiune publicată direct și numai dacă coordonatorul mai avea permisiunea
    public sealed record EfecteRetragere(int InscrieriAnulate, bool PublicareDirecta, bool RevocaPermisiunea);

    public static EfecteRetragere EfecteleRetragerii(int inscrieriActive, bool publicataDirect, bool poatePublicaDirect) =>
        new(inscrieriActive, publicataDirect, publicataDirect && poatePublicaDirect);

    // ---------- permisiunea de a publica direct (POST api/admin/coordonatori/{id}/publicare-directa) ----------

    // „permite” trebuie spus răspicat: lipsa lui din cerere nu e o luare a permisiunii (400, cu eroarea pe câmp)
    public static void VerificaPermite(bool? permite)
    {
        if (permite is null)
        {
            throw ReguliAdminConturi.DateInvalide(new Dictionary<string, string[]>
            {
                [nameof(PublicareDirectaRequest.Permite)] = ["Spune dacă permisiunea de a publica direct se dă sau se ia."]
            });
        }
    }

    // null când decizia e cu putință, altfel motivul refuzului: coordonator negăsit (404) sau o stare din care
    // permisiunea nu se poate schimba (409). Luarea permisiunii se poate oricând profilului cu cererea aprobată,
    // oricare ar fi starea contului (suspendat sau șters inclusiv): un coordonator care se întoarce nu trebuie să
    // publice direct mai departe. Darea cere în plus un cont care există, e de coordonator și nu e nici suspendat,
    // nici șters. Valoarea pe care profilul o are deja nu se mai scrie: jurnalul nu ține o schimbare care nu a
    // avut loc
    public static RezultatModerare? VerificaPermisiunea(ProfilCoordonator? profil, ProfilCont? cont, bool permite)
    {
        if (profil is null)
        {
            return RezultatModerare.Negasit("Coordonatorul nu a fost găsit.");
        }

        if (profil.StatusCerere != StatusCerereCoordonator.APROBAT)
        {
            return RezultatModerare.Conflict(
                "Doar unui coordonator cu cererea aprobată i se poate da sau lua permisiunea de a publica direct.");
        }

        // contul se cere numai la darea permisiunii: la luare nu contează starea lui
        if (permite)
        {
            if (cont is null || cont.Rol != RolUtilizator.COORDONATOR)
            {
                return RezultatModerare.Conflict("Contul nu mai este de coordonator.");
            }

            if (cont.Status == StatusUtilizator.SUSPENDAT)
            {
                return RezultatModerare.Conflict("Contul coordonatorului este suspendat.");
            }

            if (cont.Status == StatusUtilizator.STERS)
            {
                return RezultatModerare.Conflict("Contul coordonatorului este șters.");
            }
        }

        return profil.PoatePublicaDirect == permite
            ? RezultatModerare.Conflict(permite
                ? "Coordonatorul are deja permisiunea de a publica direct."
                : "Coordonatorul nu are permisiunea de a publica direct.")
            : null;
    }
}
