using System.ComponentModel.DataAnnotations;

namespace GreenLoot.Application.Auth;

// POST /api/auth/inregistrare (W01: cont nou: nume, prenume, e-mail, parolă, oraș, consimțământ GDPR)
// Lungimile maxime sunt cele din tabela utilizator
public class InregistrareRequest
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

    // regulile de complexitate le verifică Identity
    [Required(ErrorMessage = "Parola este obligatorie.")]
    public string Parola { get; set; } = "";

    [Range(1, int.MaxValue, ErrorMessage = "Alege orașul de reședință.")]
    public int OrasId { get; set; }

    // trebuie să fie true; verificata în AuthService
    public bool ConsimtamantGdpr { get; set; }
}
