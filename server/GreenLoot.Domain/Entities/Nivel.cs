namespace GreenLoot.Domain.Entities;

// Pragurile nivelurilor (raport, 3.5.5). Nivelul voluntarului nu se stochează:
// se calculează din XP-ul total, comparat cu aceste praguri.
public class Nivel
{
    public short Id { get; set; }
    public string Nume { get; set; } = "";
    public int XpMinim { get; set; }
}
