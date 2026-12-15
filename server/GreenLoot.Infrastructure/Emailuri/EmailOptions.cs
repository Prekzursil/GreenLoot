namespace GreenLoot.Infrastructure.Emailuri;

// Setările din secțiunea 'Email' a configurării. În Docker, serverul e Mailpit (http://localhost:8025),
// deci e-mailurile se pot citi acolo și nu pleacă în realitate.
public class EmailOptions
{
    public const string Sectiune = "Email";

    public bool Activ { get; set; } = true;
    public string Host { get; set; } = "localhost";
    public int Port { get; set; } = 1025;
    public bool Ssl { get; set; }
    public string Expeditor { get; set; } = "GreenLoot <notificari@greenloot.test>";

    // adresa clientului Angular, pentru linkurile din e-mailuri
    public string UrlClient { get; set; } = "http://localhost:4200";
}
