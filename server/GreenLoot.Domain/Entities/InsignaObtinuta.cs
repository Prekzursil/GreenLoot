namespace GreenLoot.Domain.Entities;

// Insignele obținute (raport, 6.1): asociere M:M utilizator–insignă.
// O insignă revocată după o anulare de puncte (CC-S3) rămâne în tabel, cu Revocata = true.
public class InsignaObtinuta
{
    public Guid UtilizatorId { get; set; }

    public int InsignaId { get; set; }
    public Insigna Insigna { get; set; } = null!;

    public DateTime ObtinutaLa { get; set; } = DateTime.UtcNow;
    public bool Revocata { get; set; }
}
