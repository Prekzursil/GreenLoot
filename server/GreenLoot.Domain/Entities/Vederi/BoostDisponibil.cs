namespace GreenLoot.Domain.Entities.Vederi;

// v_boost_disponibil (raport, 6.6): boost-uri nefolosite, nerevocate și neexpirate azi. Doar citire.
public class BoostDisponibil
{
    public int RecunoastereId { get; set; }
    public Guid VoluntarId { get; set; }
    public Guid InscriereId { get; set; }
    public short Procent { get; set; }
    public DateTime AcordataLa { get; set; }
    public DateTime ExpiraLa { get; set; }
}
