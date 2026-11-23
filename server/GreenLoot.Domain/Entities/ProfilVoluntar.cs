using GreenLoot.Domain.Enums;

namespace GreenLoot.Domain.Entities;

// Legat de utilizator prin cheia compusă (UtilizatorId, Rol), iar Rol poate fi doar VOLUNTAR (CHECK).
// Astfel baza de date refuză un profil de voluntar pentru un cont care nu e voluntar (6.3, „Rol nepotrivit”).
public class ProfilVoluntar
{
    public Guid UtilizatorId { get; set; }
    public RolUtilizator Rol { get; private set; } = RolUtilizator.VOLUNTAR;

    public List<Inscriere> Inscrieri { get; set; } = new();
}
