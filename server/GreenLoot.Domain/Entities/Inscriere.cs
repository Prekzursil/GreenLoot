using GreenLoot.Domain.Enums;

namespace GreenLoot.Domain.Entities;

public class Inscriere
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid ActiuneId { get; set; }
    public Actiune Actiune { get; set; } = null!;

    public Guid VoluntarId { get; set; }
    public ProfilVoluntar Voluntar { get; set; } = null!;

    public StatusInscriere Status { get; set; } = StatusInscriere.INSCRIS;

    public DateTime InscrisLa { get; set; } = DateTime.UtcNow;
    public DateTime? RetrasLa { get; set; }

   
    public DateTime? CheckinLa { get; set; }
    public decimal? CheckinLat { get; set; }
    public decimal? CheckinLng { get; set; }

    
    public decimal? OreValidate { get; set; }
}
