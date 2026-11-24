namespace GreenLoot.Domain.Entities;

// tabela asociativă actiune_material (M:M acțiune–material)
public class ActiuneMaterial
{
    public Guid ActiuneId { get; set; }
    public Actiune Actiune { get; set; } = null!;

    public int MaterialId { get; set; }
    public Material Material { get; set; } = null!;
}
