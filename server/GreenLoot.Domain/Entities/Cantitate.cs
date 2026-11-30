namespace GreenLoot.Domain.Entities;

// cantitatea colectată dintr-un material la o acțiune (CF-C07), completată la validare
public class Cantitate
{
    public int Id { get; set; }

    public Guid ActiuneId { get; set; }
    public Actiune Actiune { get; set; } = null!;

    public int MaterialId { get; set; }
    public Material Material { get; set; } = null!;

    public decimal Kg { get; set; }
}