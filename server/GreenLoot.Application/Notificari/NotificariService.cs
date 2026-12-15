using GreenLoot.Application.Common;
using GreenLoot.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace GreenLoot.Application.Notificari;

public class NotificareDto
{
    public long Id { get; set; }
    public string Tip { get; set; } = "";
    public string Mesaj { get; set; } = "";
    public string? Link { get; set; }
    public bool Citita { get; set; }
    public DateTime CreataLa { get; set; }
}

public class ListaNotificariDto
{
    public int Necitite { get; set; }
    public List<NotificareDto> Elemente { get; set; } = new();
}

// Notificările din aplicație (CF-V10, CF-C08). Se citesc la navigare, fără SignalR (raport, 4).
public interface INotificariService
{
    // Doar adaugă notificarea în DbContext, ca Jurnalizeaza: se salvează la același SaveChanges
    // cu decizia care a produs-o (aprobare, respingere, anulare...), deci amândouă sau niciuna.
    // Dacă trimiteEmail e true, e-mailul pleacă abia la TrimiteEmailurile(), apelat după commit.
    void Adauga(Guid utilizatorId, string tip, string mesaj, string? link = null, bool trimiteEmail = false);

    // Se apelează după commit: pune în coadă e-mailurile cerute la Adauga. Nu aruncă excepții.
    void TrimiteEmailurile();

    Task<ListaNotificariDto> ListaAsync(Guid utilizatorId, int max, CancellationToken ct = default);
    Task<int> NecititeAsync(Guid utilizatorId, CancellationToken ct = default);
    Task<bool> MarcheazaCititaAsync(Guid utilizatorId, long notificareId, CancellationToken ct = default);
    Task<int> MarcheazaToateCititeAsync(Guid utilizatorId, CancellationToken ct = default);
}

public class NotificariService(IGreenLootDbContext db, ICoadaEmailuri coada) : INotificariService
{
    private readonly List<EmailNotificare> _emailuri = new();

    public void Adauga(Guid utilizatorId, string tip, string mesaj, string? link = null, bool trimiteEmail = false)
    {
        db.Notificari.Add(new Notificare
        {
            UtilizatorId = utilizatorId,
            Tip = tip,
            Mesaj = mesaj,
            Link = link,
            Citita = false,
            CreataLa = DateTime.UtcNow
        });

        if (trimiteEmail)
            _emailuri.Add(new EmailNotificare(utilizatorId, tip, mesaj, link));
    }

    public void TrimiteEmailurile()
    {
        // o reîncercare a strategiei de execuție poate adăuga aceeași notificare de două ori
        foreach (var email in _emailuri.Distinct())
            coada.Pune(email);

        _emailuri.Clear();
    }

    public async Task<ListaNotificariDto> ListaAsync(Guid utilizatorId, int max, CancellationToken ct = default)
    {
        max = Math.Clamp(max, 1, 50);

        var elemente = await db.Notificari.AsNoTracking()
            .Where(n => n.UtilizatorId == utilizatorId)
            .OrderByDescending(n => n.CreataLa).ThenByDescending(n => n.Id)
            .Take(max)
            .Select(n => new NotificareDto
            {
                Id = n.Id,
                Tip = n.Tip,
                Mesaj = n.Mesaj,
                Link = n.Link,
                Citita = n.Citita,
                CreataLa = n.CreataLa
            })
            .ToListAsync(ct);

        foreach (var e in elemente)
            e.CreataLa = e.CreataLa.LaUtc();

        return new ListaNotificariDto
        {
            Necitite = await NecititeAsync(utilizatorId, ct),
            Elemente = elemente
        };
    }

    public Task<int> NecititeAsync(Guid utilizatorId, CancellationToken ct = default) =>
        db.Notificari.CountAsync(n => n.UtilizatorId == utilizatorId && !n.Citita, ct);

    // filtrul pe utilizator împiedică marcarea notificărilor altcuiva
    public async Task<bool> MarcheazaCititaAsync(Guid utilizatorId, long notificareId, CancellationToken ct = default) =>
        await db.Notificari
            .Where(n => n.Id == notificareId && n.UtilizatorId == utilizatorId)
            .ExecuteUpdateAsync(s => s.SetProperty(n => n.Citita, true), ct) > 0;

    public Task<int> MarcheazaToateCititeAsync(Guid utilizatorId, CancellationToken ct = default) =>
        db.Notificari
            .Where(n => n.UtilizatorId == utilizatorId && !n.Citita)
            .ExecuteUpdateAsync(s => s.SetProperty(n => n.Citita, true), ct);
}
