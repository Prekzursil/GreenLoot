namespace GreenLoot.Domain.Entities;

public class Institutie
{
    public int Id { get; set; }
    public string Denumire { get; set; } = "";
    public string Cui { get; set; } = "";
    public bool Acreditata { get; set; }
    public string? EmailContact { get; set; }
}
