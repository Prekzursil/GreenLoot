namespace GreenLoot.Application.Auth;

// Numele câmpurilor din token-ul JWT. Le folosesc atât generarea token-ului (Infrastructure),
// cât și citirea lui în API (ex. id-ul voluntarului la înscriere), ca să nu existe nume diferite
public static class ClaimeToken
{
    public const string Id = "sub";
    public const string Email = "email";
    public const string Rol = "role";
}
