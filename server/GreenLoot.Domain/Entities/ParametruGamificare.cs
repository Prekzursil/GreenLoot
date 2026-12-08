namespace GreenLoot.Domain.Entities;

// Parametrii algoritmului de puncte (raport, 3.5.4), ținuți în baza de date
// ca să poată fi schimbați fără recompilare (CF-A04, mai târziu din interfața adminului).
public class ParametruGamificare
{
    public string Cheie { get; set; } = "";
    public decimal Valoare { get; set; }
    public string Descriere { get; set; } = "";
}
