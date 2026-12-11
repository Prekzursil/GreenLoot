namespace GreenLoot.Domain.Entities;

public class Regiune
{
    public int Id { get; set; }
    public string Nume { get; set; } = null!;

    // pentru clasamentul per capita (raport, 3.5.8)
    public int? Populatie { get; set; }

    // obiectivul de kg colectate într-un an, pentru butoiul regiunii de pe hartă (Figura 4b);
    // null = regiunea nu are încă obiectiv, deci butoiul nu are procent
    public int? ObiectivKgAnual { get; set; }

    public bool Activa { get; set; } = true;

    public List<Oras> Orase { get; set; } = new();
}
