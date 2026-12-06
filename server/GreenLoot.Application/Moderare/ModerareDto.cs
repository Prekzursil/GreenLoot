using System.ComponentModel.DataAnnotations;

namespace GreenLoot.Application.Moderare;

public class CerereCoordonatorDto
{
    public Guid UtilizatorId { get; set; }
    public string Nume { get; set; } = "";
    public string Prenume { get; set; } = "";
    public string Email { get; set; } = "";
    public string Oras { get; set; } = "";
    public string Institutie { get; set; } = "";
    public bool InstitutieAcreditata { get; set; }
    public DateTime DataCererii { get; set; }
}

public class ActiunePropusaDto
{
    public Guid Id { get; set; }
    public string Titlu { get; set; } = "";
    public string Descriere { get; set; } = "";
    public string? Instructiuni { get; set; }
    public string? Echipament { get; set; }
    public string? Tinuta { get; set; }
    public string Oras { get; set; } = "";
    public string Regiune { get; set; } = "";
    public decimal Lat { get; set; }
    public decimal Lng { get; set; }
    public DateTime Inceput { get; set; }
    public DateTime Sfarsit { get; set; }
    public int NrLocuri { get; set; }
    public List<string> Materiale { get; set; } = new();
    public string Organizatie { get; set; } = "";
    public Guid CoordonatorId { get; set; }
    public string Coordonator { get; set; } = "";
    public string CoordonatorEmail { get; set; } = "";
    public DateTime CreataLa { get; set; }
}

public class ActiuneNevalidataDto
{
    public Guid Id { get; set; }
    public string Titlu { get; set; } = "";
    public string Oras { get; set; } = "";
    public DateTime Inceput { get; set; }
    public DateTime Sfarsit { get; set; }
    public string Organizatie { get; set; } = "";
    public Guid CoordonatorId { get; set; }
    public string Coordonator { get; set; } = "";
    public string CoordonatorEmail { get; set; } = "";
    public int Participanti { get; set; }
}

public class RespingereRequest
{
    [Required(ErrorMessage = "Motivul respingerii este obligatoriu.")]
    [MaxLength(500, ErrorMessage = "Motivul poate avea cel mult 500 de caractere.")]
    public string Motiv { get; set; } = "";
}

public enum TipRezultatModerare { Ok, Negasit, Conflict }

public class RezultatModerare
{
    public TipRezultatModerare Tip { get; private init; }
    public string Mesaj { get; private init; } = "";

    public static RezultatModerare Ok(string mesaj) => new() { Tip = TipRezultatModerare.Ok, Mesaj = mesaj };

    public static RezultatModerare Negasit(string mesaj) => new() { Tip = TipRezultatModerare.Negasit, Mesaj = mesaj };

    public static RezultatModerare Conflict(string mesaj) => new() { Tip = TipRezultatModerare.Conflict, Mesaj = mesaj };
}
