using System.ComponentModel.DataAnnotations;

namespace GreenLoot.Application.Auth;


public class AutentificareRequest
{
    [Required(ErrorMessage = "E-mailul este obligatoriu.")]
    [EmailAddress(ErrorMessage = "E-mailul nu este valid.")]
    [MaxLength(256, ErrorMessage = "E-mailul poate avea cel mult 256 de caractere.")]
    public string Email { get; set; } = "";

    // fără lungime maximă, în mod voit: o limită adăugată aici ar închide conturile ale căror parole sunt
    // mai lungi decât ea (o parolă lungă nu costă mai mult: PBKDF2 o folosește doar ca cheie HMAC)
    [Required(ErrorMessage = "Parola este obligatorie.")]
    public string Parola { get; set; } = "";
}
