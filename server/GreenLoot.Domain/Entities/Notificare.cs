namespace GreenLoot.Domain.Entities;

// Notificările din aplicație (CF-V10, CF-C08), citite la navigare (raport, 4: fără SignalR).
public class Notificare
{
    public long Id { get; set; }
    public Guid UtilizatorId { get; set; }

    // una dintre valorile din GreenLoot.Domain.Enums.TipuriNotificare (singura listă de tipuri)
    public string Tip { get; set; } = null!;
    public string Mesaj { get; set; } = null!;

    // ruta din client, de ex. /a/ecologizare-herastrau sau /containerul-meu
    public string? Link { get; set; }

    public bool Citita { get; set; }
    public DateTime CreataLa { get; set; } = DateTime.UtcNow;
}
