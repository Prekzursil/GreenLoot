namespace GreenLoot.Domain.Entities;

public class Regiune
{
    public int Id { get; set; }
    public string Nume { get; set; } = "";

    // pentru clasamentul per capita (3.5.8); se completează înainte de sprintul cu clasamente
    public int? Populatie { get; set; }

    public bool Activa { get; set; } = true;

    public List<Oras> Orase { get; set; } = new();
}
