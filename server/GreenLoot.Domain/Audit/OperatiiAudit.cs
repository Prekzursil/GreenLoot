namespace GreenLoot.Domain.Audit;

public static class OperatiiAudit
{
    public const string AprobareCoordonator = "APROBARE_COORDONATOR";
    public const string RespingereCoordonator = "RESPINGERE_COORDONATOR";
    public const string RetrimitereCoordonator = "RETRIMITERE_COORDONATOR"; // autorul e solicitantul
    public const string PropunereActiune = "PROPUNERE_ACTIUNE";     // autorul e coordonatorul
    public const string PublicareDirectaActiune = "PUBLICARE_DIRECTA_ACTIUNE"; // fără moderare, rangul „Păzitor al pădurii” (3.5.9)
    public const string ModificareActiune = "MODIFICARE_ACTIUNE";   // autorul e coordonatorul
    public const string RetrimitereActiune = "RETRIMITERE_ACTIUNE"; // acțiune respinsă, corectată și trimisă din nou
    public const string AprobareActiune = "APROBARE_ACTIUNE";
    public const string RespingereActiune = "RESPINGERE_ACTIUNE";
    public const string AnulareActiune = "ANULARE_ACTIUNE";
    public const string InscriereActiune = "INSCRIERE_ACTIUNE";     // autorul e voluntarul
    public const string RetragereActiune = "RETRAGERE_ACTIUNE";     // autorul e voluntarul
    public const string RetragereActiuneAdmin = "RETRAGERE_ACTIUNE_ADMIN"; // administratorul a retras o acțiune publicată (CF-A02)
    public const string AnuntActiune = "ANUNT_ACTIUNE";             // anunțul coordonatorului către înscriși (CF-C08)
    public const string ValidareActiune = "VALIDARE_ACTIUNE";
    public const string ValidareActiuneAdmin = "VALIDARE_ACTIUNE_ADMIN"; // E11: acțiune NEVALIDATA, autor adminul
    public const string ActiuneDesfasurata = "ACTIUNE_DESFASURATA"; // jobul, autor SISTEM
    public const string ActiuneNevalidata = "ACTIUNE_NEVALIDATA";  // jobul, autor SISTEM
    public const string ReamintireActiune = "REAMINTIRE_ACTIUNE";  // jobul: reamintirea cu 24 h înainte de început, autor SISTEM
    public const string ModificareOras = "MODIFICARE_ORAS";        // autorul e titularul contului
    public const string SchimbareParola = "SCHIMBARE_PAROLA";
    public const string SuspendareUtilizator = "SUSPENDARE_UTILIZATOR";     // administratorul a suspendat contul
    public const string ReactivareUtilizator = "REACTIVARE_UTILIZATOR";     // administratorul a ridicat suspendarea
    public const string DeblocheazaUtilizator = "DEBLOCARE_UTILIZATOR";     // administratorul a deblocat contul (parole greșite)
    public const string ResetareParolaAdmin = "RESETARE_PAROLA_ADMIN";      // administratorul a dat contului o parolă temporară
    public const string CreareAdministrator = "CREARE_ADMINISTRATOR";      // administratorul a creat alt administrator
    public const string SchimbarePermisiunePublicareDirecta = "SCHIMBARE_PERMISIUNE_PUBLICARE_DIRECTA"; // administratorul a dat sau a luat permisiunea de a publica direct (CF-A02)
}

public static class EntitatiAudit
{
    public const string Actiune = "actiune";
    public const string ProfilCoordonator = "profil_coordonator";
    public const string Utilizator = "utilizator";
}