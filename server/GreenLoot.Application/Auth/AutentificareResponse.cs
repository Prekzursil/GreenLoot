namespace GreenLoot.Application.Auth;

public class AutentificareResponse
{
    public string Token { get; init; } = "";

    public DateTime ExpiraLa { get; init; }

    public UtilizatorAutentificat Utilizator { get; init; } = null!;

    // true când parola contului a fost generată de administrator (o resetare sau un cont creat de el) și nu a
    // fost încă schimbată: până atunci, din căile autorizate trec numai pagina contului, schimbarea parolei și
    // notificările, iar celelalte primesc 403 (StareContMiddleware)
    public bool TrebuieSchimbataParola { get; init; }
}

public class UtilizatorAutentificat
{
    public Guid Id { get; init; }
    public string Email { get; init; } = "";
    public string Nume { get; init; } = "";
    public string Prenume { get; init; } = "";

    public string Rol { get; init; } = "";
}
