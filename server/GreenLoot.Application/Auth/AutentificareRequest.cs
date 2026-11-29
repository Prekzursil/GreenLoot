using System.ComponentModel.DataAnnotations;

namespace GreenLoot.Application.Auth;


public class AutentificareRequest
{
    [Required(ErrorMessage = "E-mailul este obligatoriu.")]
    [EmailAddress(ErrorMessage = "E-mailul nu este valid.")]
    public string Email { get; set; } = "";

    [Required(ErrorMessage = "Parola este obligatorie.")]
    public string Parola { get; set; } = "";
}
