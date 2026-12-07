using GreenLoot.Application.Actiuni;

namespace GreenLoot.Application.Validare;

public class InscrisPentruValidareDto
{
    public Guid InscriereId { get; set; }
    public string Nume { get; set; } = "";
    public string Prenume { get; set; } = "";
    public string Email { get; set; } = "";
}

public class ListaValidareDto
{
    public Guid ActiuneId { get; set; }
    public string Titlu { get; set; } = "";
    public string Status { get; set; } = "";
    public DateTime Inceput { get; set; }
    public DateTime Sfarsit { get; set; }
    public decimal DurataOre { get; set; }
    public List<MaterialDto> Materiale { get; set; } = new();
    public List<InscrisPentruValidareDto> Inscrisi { get; set; } = new();
}

// decizia pentru un voluntar înscris: prezent (cu ore) sau absent
public class DecizieInscriere
{
    public Guid InscriereId { get; set; }
    public bool Prezent { get; set; }
    public decimal? Ore { get; set; }
}

public class CantitateRequest
{
    public int MaterialId { get; set; }
    public decimal Kg { get; set; }
}

public class ValidareRequest
{
    public List<DecizieInscriere> Decizii { get; set; } = new();
    public List<CantitateRequest> Cantitati { get; set; } = new();
}

public class RaspunsValidare
{
    public Guid ActiuneId { get; set; }
    public string Status { get; set; } = "";
    public int Prezenti { get; set; }
    public int Absenti { get; set; }
}

// datele de afișare ale unui voluntar; vin din tabela de conturi (Infrastructure)
public record DateVoluntar(string Nume, string Prenume, string Email);

public interface IDateVoluntari
{
    Task<Dictionary<Guid, DateVoluntar>> DupaIdAsync(IEnumerable<Guid> ids, CancellationToken ct);
}