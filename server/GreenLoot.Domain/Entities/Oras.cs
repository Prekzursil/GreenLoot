namespace GreenLoot.Domain.Entities;

public class Oras
{
    public int Id { get; set; }

    public int RegiuneId { get; set; }
    public Regiune Regiune { get; set; } = null!;

    public string Nume { get; set; } = "";
    public decimal Lat { get; set; }
    public decimal Lng { get; set; }
}
