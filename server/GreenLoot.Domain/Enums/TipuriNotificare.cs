namespace GreenLoot.Domain.Enums;

// Tipurile notificărilor din aplicație (CF-V10, CF-C08): singura listă de valori.
// Valoarea se salvează ca text în notificare.tip și ajunge la client în câmpul „tip”.
public static class TipuriNotificare
{
    // gamificare (le primește voluntarul)
    public const string PuncteAcordate = "PUNCTE_ACORDATE";
    public const string InsignaObtinuta = "INSIGNA_OBTINUTA";
    public const string RecunoasterePrimita = "RECUNOASTERE_PRIMITA";
    public const string ParticipareValidata = "PARTICIPARE_VALIDATA";
    public const string RangSchimbat = "RANG_SCHIMBAT";

    // înscrieri (le primește voluntarul)
    public const string InscriereConfirmata = "INSCRIERE_CONFIRMATA";

    // acțiuni (le primește coordonatorul)
    public const string ActiuneAprobata = "ACTIUNE_APROBATA";
    public const string ActiuneRespinsa = "ACTIUNE_RESPINSA";
    public const string ActiuneValidata = "ACTIUNE_VALIDATA"; // validarea făcută de administrator (E11)
    public const string ActiuneDesfasurata = "ACTIUNE_DESFASURATA"; // jobul: acțiunea s-a încheiat
    public const string ActiuneNevalidata = "ACTIUNE_NEVALIDATA"; // jobul: termenul de validare a trecut

    // acțiuni (le primesc voluntarii înscriși)
    public const string ActiuneAnulata = "ACTIUNE_ANULATA";
    public const string ActiuneModificata = "ACTIUNE_MODIFICATA";
    public const string ReamintireActiune = "REAMINTIRE_ACTIUNE"; // jobul: acțiunea începe în următoarele 24 de ore

    // cereri de cont de coordonator (le primește solicitantul)
    public const string CerereAprobata = "CERERE_APROBATA";
    public const string CerereRespinsa = "CERERE_RESPINSA";

    // anunțul coordonatorului către voluntarii înscriși (CF-C08)
    public const string Anunt = "ANUNT";

    // propriul cont (le primește contul asupra căruia a hotărât administratorul)
    public const string ContSuspendat = "CONT_SUSPENDAT";     // administratorul a suspendat contul
    public const string ContReactivat = "CONT_REACTIVAT";     // administratorul a ridicat suspendarea
    public const string ParolaResetata = "PAROLA_RESETATA";   // administratorul a resetat parola; parola nu e în mesaj

    // retragerea unei acțiuni publicate, făcută de administrator (CF-A02): o primește coordonatorul și voluntarii înscriși
    public const string ActiuneRetrasa = "ACTIUNE_RETRASA";

    // permisiunea de a publica fără moderare (le primește coordonatorul)
    public const string PublicareDirectaAcordata = "PUBLICARE_DIRECTA_ACORDATA";     // administratorul i-a dat-o
    public const string PublicareDirectaRevocata = "PUBLICARE_DIRECTA_REVOCATA";     // administratorul i-a luat-o, sau i-a retras o acțiune publicată direct
}
