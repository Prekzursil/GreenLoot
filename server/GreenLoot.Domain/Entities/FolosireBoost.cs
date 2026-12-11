namespace GreenLoot.Domain.Entities;

// Folosirea unui boost la o participare ulterioară (raport, 6.1): leagă recunoașterea de tranzacția
// BONUS_RECUNOASTERE pe care a produs-o. Cel mult un boost pe participare (InscriereId UNIQUE).
// Cheile compuse garantează că recunoașterea, tranzacția și înscrierea sunt ale aceluiași voluntar.
public class FolosireBoost
{
    public int RecunoastereId { get; set; }
    public Guid VoluntarId { get; set; }
    public Recunoastere Recunoastere { get; set; } = null!;

    public long TranzactieId { get; set; }
    public Guid InscriereId { get; set; }
    public TranzactiePuncte Tranzactie { get; set; } = null!;
}
