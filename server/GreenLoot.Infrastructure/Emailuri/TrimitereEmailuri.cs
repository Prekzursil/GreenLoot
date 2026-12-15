using System.Net.Mail;
using System.Text;
using GreenLoot.Application.Auth;
using GreenLoot.Application.Notificari;
using GreenLoot.Domain.Entities;
using GreenLoot.Domain.Enums;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace GreenLoot.Infrastructure.Emailuri;

// Trimite pe SMTP e-mailurile puse în coadă după commit (CF-V10, CF-C08)
public sealed class TrimitereEmailuri(
    CoadaEmailuri coada,
    IServiceScopeFactory scopuri,
    IOptions<EmailOptions> optiuni,
    ILogger<TrimitereEmailuri> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await foreach (var email in coada.Cititor.ReadAllAsync(stoppingToken))
            {
                await TrimiteAsync(email, stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // oprirea API-ului
        }
    }

    private async Task TrimiteAsync(EmailNotificare email, CancellationToken ct)
    {
        var o = optiuni.Value;
        if (!o.Activ)
        {
            return;
        }

        try
        {
            // IConturiService e scoped, deci fiecare e-mail primește un scope nou, ca jobul de statusuri
            await using var scope = scopuri.CreateAsyncScope();
            var conturi = scope.ServiceProvider.GetRequiredService<IConturiService>();
            var date = await conturi.DateConturiAsync([email.UtilizatorId], ct);

            // conturile suspendate sau șterse nu mai primesc e-mailuri
            if (!date.TryGetValue(email.UtilizatorId, out var cont)
                || cont.Status != StatusUtilizator.ACTIV
                || string.IsNullOrWhiteSpace(cont.Email))
            {
                return;
            }

            using var mesaj = new MailMessage(o.Expeditor, cont.Email)
            {
                Subject = "GreenLoot: " + Subiect(email.Tip),
                Body = Corp(cont.Prenume, email, o.UrlClient),
                SubjectEncoding = Encoding.UTF8,
                BodyEncoding = Encoding.UTF8,
                HeadersEncoding = Encoding.UTF8
            };
            using var client = new SmtpClient(o.Host, o.Port)
            {
                EnableSsl = o.Ssl,
                Timeout = 10_000
            };
            await client.SendMailAsync(mesaj, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // un e-mail netrimis nu oprește coada; notificarea din aplicație există oricum
            log.LogWarning(ex, "E-mailul de tip {Tip} nu a putut fi trimis", email.Tip);
        }
    }

    private static string Subiect(string tip) => tip switch
    {
        TipNotificare.CerereAprobata => "cererea ta de coordonator a fost aprobată",
        TipNotificare.CerereRespinsa => "cererea ta de coordonator a fost respinsă",
        TipNotificare.ActiuneAnulata => "o acțiune la care erai înscris a fost anulată",
        TipNotificare.ActiuneModificata => "s-a schimbat data sau ora unei acțiuni",
        TipNotificare.ReamintireActiune => "acțiunea la care te-ai înscris începe în curând",
        TipNotificare.ReamintireValidare => "validează participarea voluntarilor",
        _ => "notificare nouă"
    };

    private static string Corp(string prenume, EmailNotificare email, string urlClient)
    {
        var text = new StringBuilder();
        text.AppendLine(string.IsNullOrWhiteSpace(prenume) ? "Bună," : $"Bună, {prenume},");
        text.AppendLine();
        text.AppendLine(email.Mesaj);

        if (!string.IsNullOrEmpty(email.Link))
        {
            text.AppendLine();
            text.AppendLine($"Detalii: {urlClient.TrimEnd('/')}{email.Link}");
        }

        text.AppendLine();
        text.AppendLine("Mesaj trimis automat de GreenLoot.");
        return text.ToString();
    }
}
