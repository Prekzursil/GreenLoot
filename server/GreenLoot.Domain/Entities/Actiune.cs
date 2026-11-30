using GreenLoot.Domain.Enums;

namespace GreenLoot.Domain.Entities;

public class Actiune
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid CoordonatorId { get; set; }
    public ProfilCoordonator Coordonator { get; set; } = null!;

    public int OrasId { get; set; }
    public Oras Oras { get; set; } = null!;

    public string Titlu { get; set; } = "";
    public string Descriere { get; set; } = "";
    public string? Instructiuni { get; set; }
    public string? Echipament { get; set; }
    public string? Tinuta { get; set; }

    // punctul de întâlnire
    public decimal Lat { get; set; }
    public decimal Lng { get; set; }
    public int RazaCheckinM { get; set; } = 200;

    // în UTC
    public DateTime Inceput { get; set; }
    public DateTime Sfarsit { get; set; }

    public int NrLocuri { get; set; }
    public StatusActiune Status { get; set; } = StatusActiune.PROPUSA;

    
    public string Slug { get; set; } = "";

 
    public string SecretQr { get; set; } = "";
    // anularea de către coordonator (CF-C03)
    public DateTime? AnulataLa { get; set; }
    public MotivAnulare? MotivAnulare { get; set; }
    public DateTime? ValidataLa { get; set; }
    public DateTime CreataLa { get; set; } = DateTime.UtcNow;

    public List<ActiuneMaterial> Materiale { get; set; } = new();
    public List<Inscriere> Inscrieri { get; set; } = new();

    public List<Cantitate> Cantitati { get; set; } = new();
}
