using System.Threading.Channels;
using GreenLoot.Application.Notificari;

namespace GreenLoot.Infrastructure.Emailuri;

// Coada din memorie a e-mailurilor de notificare, golită de TrimitereEmailuri
public sealed class CoadaEmailuri : ICoadaEmailuri
{
    // limita protejează memoria dacă serverul de e-mail e oprit mult timp; la depășire se pierd cele mai vechi
    private readonly Channel<EmailNotificare> _canal = Channel.CreateBounded<EmailNotificare>(
        new BoundedChannelOptions(1000)
        {
            FullMode = BoundedChannelFullMode.DropOldest,
            SingleReader = true
        });

    public void Pune(EmailNotificare email) => _canal.Writer.TryWrite(email);

    public ChannelReader<EmailNotificare> Cititor => _canal.Reader;
}
