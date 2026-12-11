namespace GreenLoot.Domain.Entities.Vederi;

// v_clasament_regiuni. Doar citire.
// Clasamentul (raport, 3.5.8): XP acordat în ultimele 30 de zile pentru acțiunile din regiune, la 100 000 de locuitori.
// Butoiul de pe hartă (Figura 4b): kg validate în ultimele 12 luni / obiectivul anual al regiunii, cel mult 100%.
public class ClasamentRegiune
{
    public int RegiuneId { get; set; }
    public string Nume { get; set; } = null!;
    public int? Populatie { get; set; }

    // clasament
    public long Xp30Zile { get; set; }
    public long Voluntari30Zile { get; set; }
    public decimal? Scor { get; set; }

    // butoi
    public int? ObiectivKgAnual { get; set; }
    public decimal Kg12Luni { get; set; }
    public long Actiuni12Luni { get; set; }
    public long Voluntari12Luni { get; set; }
    public decimal? Procent { get; set; }   // null dacă regiunea nu are obiectiv
}
