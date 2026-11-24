namespace GreenLoot.Domain.Entities;

public class Material
{
    public int Id { get; set; }
    public string Denumire { get; set; } = "";

    // culoarea folosită în reprezentarea vizuală a progresului, ex. "#F2C94C"
    public string? CuloareFrunza { get; set; }
}
