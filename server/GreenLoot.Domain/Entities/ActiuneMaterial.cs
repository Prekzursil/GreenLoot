namespace GreenLoot.Domain.Entities;


public class ActiuneMaterial
{
    public Guid ActiuneId { get; set; }
    public Actiune Actiune { get; set; } = null!;

    public int MaterialId { get; set; }
    public Material Material { get; set; } = null!;
}
