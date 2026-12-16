using GreenLoot.Application.Actiuni;
using System.ComponentModel.DataAnnotations;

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

    // calculate pe server, ca clientul să nu repete regulile (8.4, E11)
    public bool PoateValida { get; set; }
    public string? MotivBlocare { get; set; }
    public bool DeAdministrator { get; set; }

    // recunoașterea o acordă doar coordonatorul acțiunii (CF-C12)
    public bool PoateRecunoaste { get; set; }
    public int MaxRecunoasteri { get; set; }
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

// recunoașterea (boost-ul) acordată unui voluntar prezent, la validare
public class RecunoastereRequest
{
    public Guid InscriereId { get; set; }
    public string? Mesaj { get; set; }
}

// listele sunt obligatorii în cerere (un JSON cu null cauza eroare 500 în serviciu: CR-1.4);
// pot fi goale, iar orele, kilogramele și recunoașterile se verifică în serviciu, cu baza de date
public class ValidareRequest
{
    [Required(ErrorMessage = "Lista deciziilor este obligatorie.")]
    public List<DecizieInscriere> Decizii { get; set; } = new();

    [Required(ErrorMessage = "Lista cantităților este obligatorie.")]
    public List<CantitateRequest> Cantitati { get; set; } = new();

    [Required(ErrorMessage = "Lista recunoașterilor este obligatorie.")]
    public List<RecunoastereRequest> Recunoasteri { get; set; } = new();
}

public class RaspunsValidare
{
    public Guid ActiuneId { get; set; }
    public string Status { get; set; } = "";
    public int Prezenti { get; set; }
    public int Absenti { get; set; }
    public int Recunoasteri { get; set; }
}

// datele de afișare ale unui voluntar; vin din tabela de conturi (Infrastructure)
public record DateVoluntar(string Nume, string Prenume, string Email);

public interface IDateVoluntari
{
    Task<Dictionary<Guid, DateVoluntar>> DupaIdAsync(IEnumerable<Guid> ids, CancellationToken ct);
}
