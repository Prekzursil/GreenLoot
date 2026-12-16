using System.ComponentModel.DataAnnotations;

namespace GreenLoot.Application.Anunturi;

// Ce trimite coordonatorul: mesajul anunțului, de 1 până în 500 de caractere.
public class AnuntRequest
{
    [Required(ErrorMessage = "Mesajul anunțului este obligatoriu.")]
    [MaxLength(AnunturiService.LungimeMaxima, ErrorMessage = "Mesajul anunțului poate avea cel mult 500 de caractere.")]
    public string Mesaj { get; set; } = "";
}
