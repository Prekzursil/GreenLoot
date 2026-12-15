namespace GreenLoot.Domain.Audit;

public static class OperatiiAudit
{
    public const string AprobareCoordonator = "APROBARE_COORDONATOR";
    public const string RespingereCoordonator = "RESPINGERE_COORDONATOR";
    public const string RetrimitereCoordonator = "RETRIMITERE_COORDONATOR"; // autorul e solicitantul
    public const string AprobareActiune = "APROBARE_ACTIUNE";
    public const string RespingereActiune = "RESPINGERE_ACTIUNE";
    public const string AnulareActiune = "ANULARE_ACTIUNE";
    public const string ValidareActiune = "VALIDARE_ACTIUNE";
    public const string ValidareActiuneAdmin = "VALIDARE_ACTIUNE_ADMIN"; // E11: acțiune NEVALIDATA, autor adminul
    public const string ActiuneDesfasurata = "ACTIUNE_DESFASURATA"; // jobul, autor SISTEM
    public const string ActiuneNevalidata = "ACTIUNE_NEVALIDATA";  // jobul, autor SISTEM
    // reamintirile trimise de job (autor SISTEM), ca să nu plece de două ori
    public const string ReamintireInscrisi = "REAMINTIRE_INSCRISI";
    public const string ReamintireValidare3 = "REAMINTIRE_VALIDARE_3";
    public const string ReamintireValidare6 = "REAMINTIRE_VALIDARE_6";
    public const string ModificareOras = "MODIFICARE_ORAS";        // autorul e titularul contului
    public const string SchimbareParola = "SCHIMBARE_PAROLA";
}

public static class EntitatiAudit
{
    public const string Actiune = "actiune";
    public const string ProfilCoordonator = "profil_coordonator";
    public const string Utilizator = "utilizator";
}