namespace GreenLoot.Domain.Entities.Vederi;

// v_clasament_regiuni (raport, 3.5.8): XP acordat în ultimele 30 de zile pentru acțiunile din regiune,
// la 100 000 de locuitori. KgTotal (acțiuni validate, din totdeauna) e pentru butoiul regiunii. Doar citire.
public class ClasamentRegiune
{
    public int RegiuneId { get; set; }
    public string Nume { get; set; } = null!;
    public int? Populatie { get; set; }
    public long Xp30Zile { get; set; }
    public long Voluntari30Zile { get; set; }
    public decimal? Scor { get; set; }
    public decimal KgTotal { get; set; }
}
