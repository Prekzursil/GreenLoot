using System.ComponentModel.DataAnnotations;

namespace GreenLoot.Application.CereriCoordonator;

public class CerereCoordonatorRequest
{
    [Required(ErrorMessage = "Numele este obligatoriu.")]
    [MaxLength(60, ErrorMessage = "Numele poate avea cel mult 60 de caractere.")]
    public string Nume { get; set; } = "";

    [Required(ErrorMessage = "Prenumele este obligatoriu.")]
    [MaxLength(60, ErrorMessage = "Prenumele poate avea cel mult 60 de caractere.")]
    public string Prenume { get; set; } = "";

    [Required(ErrorMessage = "E-mailul este obligatoriu.")]
    [EmailAddress(ErrorMessage = "E-mailul nu este valid.")]
    [MaxLength(256, ErrorMessage = "E-mailul poate avea cel mult 256 de caractere.")]
    public string Email { get; set; } = "";

    [Required(ErrorMessage = "Parola este obligatorie.")]
    [MaxLength(128, ErrorMessage = "Parola poate avea cel mult 128 de caractere.")]
    public string Parola { get; set; } = "";

    [Range(1, int.MaxValue, ErrorMessage = "Alege orașul de reședință.")]
    public int OrasId { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Alege instituția.")]
    public int InstitutieId { get; set; }

    public bool ConsimtamantGdpr { get; set; }
}
