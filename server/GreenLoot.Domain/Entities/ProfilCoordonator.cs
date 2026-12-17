using GreenLoot.Domain.Enums;

namespace GreenLoot.Domain.Entities;

// Legat de utilizator prin cheia compusă (UtilizatorId, Rol), iar Rol poate fi doar COORDONATOR (CHECK).
// Scorul și rangul nu se stochează: se calculează în v_scor_coordonator (6.6).
public class ProfilCoordonator
{
    public Guid UtilizatorId { get; set; }
    public RolUtilizator Rol { get; private set; } = RolUtilizator.COORDONATOR;

    public int InstitutieId { get; set; }
    public Institutie Institutie { get; set; } = null!;

    public StatusCerereCoordonator StatusCerere { get; set; } = StatusCerereCoordonator.IN_ASTEPTARE;

    // administratorul care a aprobat cererea
    public Guid? AprobatDeId { get; set; }

    // permisiunea explicită a administratorului de a publica acțiuni fără moderare: o dă doar administratorul,
    // retragerea unei acțiuni publicate direct de el o revocă, iar rangul „Păzitor al pădurii” singur nu ajunge
    public bool PoatePublicaDirect { get; set; }

    public List<Actiune> Actiuni { get; set; } = new();
}
