using GreenLoot.Domain.Enums;
using Microsoft.AspNetCore.Identity;

namespace GreenLoot.Infrastructure.Identity;

// Tabela „utilizator” din raport. Identity se ocupă de email, parolă (hash), blocare etc.
// Rolul este o coloană simplă, un singur rol per cont, ca în raport (nu folosim tabelele de roluri din Identity).
public class ApplicationUser : IdentityUser<Guid>
{
    public string Nume { get; set; } = "";
    public string Prenume { get; set; } = "";

    public RolUtilizator Rol { get; set; } = RolUtilizator.VOLUNTAR;
    public StatusUtilizator Status { get; set; } = StatusUtilizator.ACTIV;

    // orașul de reședință (obligatoriu în raport)
    public int OrasId { get; set; }

    // consimțământul GDPR dat la înregistrare
    public DateTime? ConsimtamantLa { get; set; }

    public DateTime CreatLa { get; set; } = DateTime.UtcNow;
}
