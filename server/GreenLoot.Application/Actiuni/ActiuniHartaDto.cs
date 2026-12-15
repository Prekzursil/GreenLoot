namespace GreenLoot.Application.Actiuni;

public class ActiunePeHartaDto
{
    public Guid Id { get; set; }
    public string Slug { get; set; } = "";
    public string Titlu { get; set; } = "";
    public int OrasId { get; set; }
    public string Oras { get; set; } = "";
    public int RegiuneId { get; set; }
    public string Regiune { get; set; } = "";
    public DateTime Inceput { get; set; }
    public DateTime Sfarsit { get; set; }
    public decimal Lat { get; set; }
    public decimal Lng { get; set; }
}

public class ActiuniPeHartaDto
{
    public List<ActiunePeHartaDto> Elemente { get; set; } = new();
    // toate acțiunile găsite; pe hartă se trimit cel mult primele 500
    public int Total { get; set; }
}
