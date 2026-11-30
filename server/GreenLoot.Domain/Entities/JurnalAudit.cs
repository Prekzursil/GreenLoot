namespace GreenLoot.Domain.Entities;

// Jurnalul operațiilor sensibile (CC-S2). Doar de adăugare: triggerele refuză UPDATE și DELETE.
// Operațiile automate (jobul) au ca autor contul SISTEM.
public class JurnalAudit
{
    public long Id { get; set; }
    public Guid ActorId { get; set; }
    public string Operatie { get; set; } = "";
    public string Entitate { get; set; } = "";
    public string EntitateId { get; set; } = "";

    // JSON, de ex. {"motiv":"Locația nu e precizată"}
    public string Detalii { get; set; } = "{}";

    public DateTime La { get; set; } = DateTime.UtcNow;
}