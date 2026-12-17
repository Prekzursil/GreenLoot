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

// un coordonator cu cererea aprobată, din lista administratorului (GET api/admin/coordonatori). Un cont șters sau
// suspendat rămâne în listă: administratorul trebuie să vadă și să poată lua permisiunea de a publica direct, ceea
// ce se poate la orice stare a contului. A o da cere în plus un cont de coordonator, activ (ReguliModerare)
public class CoordonatorAdminDto
{
    public Guid UtilizatorId { get; set; }
    public string Nume { get; set; } = "";
    public string Prenume { get; set; } = "";
    public string Email { get; set; } = "";
    public string Institutie { get; set; } = "";
    public string Rang { get; set; } = "";
    public bool PoatePublicaDirect { get; set; }
}

// o acțiune publicată direct de coordonator, fără moderare (GET api/admin/actiuni-publicate-direct)
public class ActiunePublicataDirectDto
{
    public Guid Id { get; set; }
    public string Titlu { get; set; } = "";
    public string Slug { get; set; } = "";
    public DateTime Inceput { get; set; }
    public DateTime Sfarsit { get; set; }
    public Guid CoordonatorId { get; set; }
    public string CoordonatorNume { get; set; } = "";
    public string CoordonatorPrenume { get; set; } = "";
    public string Institutie { get; set; } = "";
    public int NrInscrisi { get; set; }
    public DateTime PublicataLa { get; set; }
}

public class RespingereRequest
{
    [Required(ErrorMessage = "Motivul respingerii este obligatoriu.")]
    [MaxLength(500, ErrorMessage = "Motivul poate avea cel mult 500 de caractere.")]
    public string Motiv { get; set; } = "";
}

// motivul retragerii unei acțiuni publicate (POST api/admin/actiuni/{id}/retragere): obligatoriu, de la un caracter
// la 500, după scoaterea spațiilor de la capete. Fără atribute de validare, ca la conturi, și poate fi null (altfel
// frameworkul l-ar refuza el, cu mesajul lui implicit): regula e în ReguliModerare, unde lungimea se măsoară după
// curățare, iar refuzul e 400 cu eroarea pe câmp
public class RetragereRequest
{
    public string? Motiv { get; set; }
}

// dă sau ia permisiunea de a publica direct (POST api/admin/coordonatori/{id}/publicare-directa). „permite” lipsă
// din cerere nu înseamnă „false”: o cerere fără el e refuzată, ca permisiunea să nu i se ia cuiva din greșeală
public class PublicareDirectaRequest
{
    public bool? Permite { get; set; }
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
