namespace GreenLoot.Domain.Entities;

// Recunoașterea acordată de coordonator la validare (CF-C12): item „Boost +10% XP”, valabil 30 de zile.
// Cheia străină compusă (InscriereId, VoluntarId) → inscriere(id, voluntar_id): boost-ul e al voluntarului
// din înscrierea la care a fost acordat (raport, 6.3). Triggerele impun: doar VALIDAT, cel mult 3 pe acțiune.
public class Recunoastere
{
    public int Id { get; set; }

    public Guid InscriereId { get; set; }
    public Guid VoluntarId { get; set; }
    public Inscriere Inscriere { get; set; } = null!;

    public string? Mesaj { get; set; }

    // procentul și valabilitatea se copiază din parametri în momentul acordării
    public short Procent { get; set; }
    public DateTime AcordataLa { get; set; } = DateTime.UtcNow;
    public DateTime ExpiraLa { get; set; }

    public bool Revocata { get; set; }
}
