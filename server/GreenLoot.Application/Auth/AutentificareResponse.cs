namespace GreenLoot.Application.Auth;

public class AutentificareResponse
{
    public string Token { get; init; } = "";

    public DateTime ExpiraLa { get; init; }

    public UtilizatorAutentificat Utilizator { get; init; } = null!;
}

public class UtilizatorAutentificat
{
    public Guid Id { get; init; }
    public string Email { get; init; } = "";
    public string Nume { get; init; } = "";
    public string Prenume { get; init; } = "";

    public string Rol { get; init; } = "";
}
