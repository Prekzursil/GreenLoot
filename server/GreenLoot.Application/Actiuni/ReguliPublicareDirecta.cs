namespace GreenLoot.Application.Actiuni;

// publicarea directă, fără moderare (găsirea R-31 din audit): un coordonator își creează acțiunea direct aprobată
// numai când are amândouă permisiunea dată explicit de administrator (ProfilCoordonator.PoatePublicaDirect) și rangul
// „Păzitor al pădurii”. Rangul singur nu ajunge: îl atinge și un coordonator cu voluntari înregistrați de el însuși.
// Regula e pură; citirea permisiunii și a rangului din baza de date e în ActiuniCoordonatorService.
public static class ReguliPublicareDirecta
{
    public static bool Permite(bool arePermisiune, bool areRangPazitor) => arePermisiune && areRangPazitor;
}
