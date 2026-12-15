namespace GreenLoot.Domain.Entities;

// Notificările din aplicație (CF-V10, CF-C08), citite la navigare (raport, 4: fără SignalR).
public class Notificare
{
    public long Id { get; set; }
    public Guid UtilizatorId { get; set; }

    public string Tip { get; set; } = null!;
    public string Mesaj { get; set; } = null!;

    // ruta din client, de ex. /a/ecologizare-herastrau sau /containerul-meu
    public string? Link { get; set; }

    public bool Citita { get; set; }
    public DateTime CreataLa { get; set; } = DateTime.UtcNow;
}

public static class TipNotificare
{
    public const string PuncteAcordate = "PUNCTE_ACORDATE";
    public const string InsignaObtinuta = "INSIGNA_OBTINUTA";
    public const string RecunoasterePrimita = "RECUNOASTERE_PRIMITA";
    public const string ActiuneAprobata = "ACTIUNE_APROBATA";
    public const string ActiuneRespinsa = "ACTIUNE_RESPINSA";
    public const string ActiuneAnulata = "ACTIUNE_ANULATA";
    public const string ActiuneValidata = "ACTIUNE_VALIDATA";
    public const string CerereAprobata = "CERERE_APROBATA";
    public const string CerereRespinsa = "CERERE_RESPINSA";
    public const string InscriereConfirmata = "INSCRIERE_CONFIRMATA";
    public const string ActiuneModificata = "ACTIUNE_MODIFICATA";
    public const string ActiuneIncheiata = "ACTIUNE_INCHEIATA";      // jobul: acțiunea așteaptă validarea
    public const string ActiuneNevalidata = "ACTIUNE_NEVALIDATA";    // jobul: au trecut 7 zile (E11)
    public const string ReamintireActiune = "REAMINTIRE_ACTIUNE";    // jobul: cu 24 h înainte (E2)
    public const string ReamintireValidare = "REAMINTIRE_VALIDARE";  // jobul: la 3 și la 6 zile după acțiune
    public const string RangSchimbat = "RANG_SCHIMBAT";
    public const string Anunt = "ANUNT";
}
