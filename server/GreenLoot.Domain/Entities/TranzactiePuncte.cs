using GreenLoot.Domain.Enums;

namespace GreenLoot.Domain.Entities;

// Registrul de puncte (CC-S2): doar de adăugare, triggerele refuză UPDATE și DELETE.
// XP-ul total, Frunzele și nivelul se calculează din el, nu se stochează.
// Cheia străină compusă (InscriereId, UtilizatorId) → inscriere(id, voluntar_id) garantează
// că tranzacția aparține voluntarului din înscrierea la care trimite (raport, 6.3).
public class TranzactiePuncte
{
    public long Id { get; set; }

    public Guid UtilizatorId { get; set; }

    public Guid InscriereId { get; set; }
    public Inscriere Inscriere { get; set; } = null!;

    public MonedaPuncte Moneda { get; set; }
    public int Valoare { get; set; }
    public MotivTranzactie Motiv { get; set; }

    public DateTime CreataLa { get; set; } = DateTime.UtcNow;
}
