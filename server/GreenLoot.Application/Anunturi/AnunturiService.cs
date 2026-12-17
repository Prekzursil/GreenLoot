using GreenLoot.Application.Common;
using GreenLoot.Application.Notificari;
using GreenLoot.Domain.Audit;
using GreenLoot.Domain.Entities;
using GreenLoot.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace GreenLoot.Application.Anunturi;

// Anunțul coordonatorului către voluntarii înscriși la acțiunea lui (CF-C08).
public interface IAnunturiService
{
    // Întoarce câți voluntari au primit anunțul.
    Task<int> AdaugaAsync(Guid actiuneId, Guid coordonatorId, string mesaj, CancellationToken ct = default);
}

public class AnunturiService(IGreenLootDbContext db, INotificariService notificari) : IAnunturiService
{
    public const int LungimeMaxima = 500;

    // cel mult atâtea anunțuri la aceeași acțiune în fereastra de 24 de ore (lângă limita pe minut din
    // LimitareCereri): fiecare anunț ajunge la toți voluntarii înscriși la acțiune
    public const int MaximAnunturiPeZi = 20;
    private static readonly TimeSpan FereastraAnunturi = TimeSpan.FromHours(24);

    public async Task<int> AdaugaAsync(Guid actiuneId, Guid coordonatorId, string mesaj, CancellationToken ct = default)
    {
        // aceleași reguli ca în AnuntRequest, verificate și aici, pentru apelurile care ocolesc model bindingul
        var text = mesaj?.Trim() ?? "";
        if (text.Length == 0)
        {
            throw EroareRegulaAfaceri.Invalid("Mesajul anunțului este obligatoriu.");
        }
        if (text.Length > LungimeMaxima)
        {
            throw EroareRegulaAfaceri.Invalid($"Mesajul anunțului poate avea cel mult {LungimeMaxima} de caractere.");
        }

        return await Tranzactii.CuReincercareAsync(db, async token =>
        {
            // rândul rămâne blocat până la commit, ca anunțul să nu se intercaleze cu o anulare a acțiunii
            var actiune = (await db.Actiuni
                    .FromSql($"SELECT * FROM actiune WHERE id = {actiuneId} FOR UPDATE")
                    .ToListAsync(token))
                .SingleOrDefault();

            if (actiune is null)
            {
                throw EroareRegulaAfaceri.Negasit("Acțiunea nu a fost găsită.");
            }
            if (actiune.CoordonatorId != coordonatorId)
            {
                throw EroareRegulaAfaceri.Interzis("Poți trimite anunțuri doar la acțiunile tale.");
            }
            if (actiune.Status != StatusActiune.APROBATA)
            {
                throw EroareRegulaAfaceri.Conflict("Anunțurile se trimit doar la o acțiune aprobată.");
            }

            // plafonul pe acțiune se verifică tot sub rândul blocat, ca două cereri trimise odată să nu
            // treacă amândouă peste ultimul loc; numărătoarea e în jurnal, la același SaveChanges cu anunțul
            var deLa = DateTime.UtcNow - FereastraAnunturi;
            var recente = await db.JurnalAudit
                .CountAsync(j => j.Operatie == OperatiiAudit.AnuntActiune
                    && j.EntitateId == actiuneId.ToString()
                    && j.La >= deLa, token);
            if (recente >= MaximAnunturiPeZi)
            {
                throw EroareRegulaAfaceri.PreaMulteCereri(
                    $"Această acțiune a primit deja {MaximAnunturiPeZi} anunțuri în ultimele 24 de ore.");
            }

            // destinatarii: voluntarii cu o înscriere care nu a fost retrasă și nu a fost anulată
            var destinatari = await db.Inscrieri
                .Where(i => i.ActiuneId == actiuneId
                            && i.Status != StatusInscriere.RETRAS
                            && i.Status != StatusInscriere.ANULAT)
                .Select(i => i.VoluntarId)
                .ToListAsync(token);

            // notificările, intrarea în jurnal și niciun alt rând nu se salvează separat: același SaveChanges
            foreach (var voluntarId in destinatari)
            {
                notificari.Adauga(voluntarId, TipuriNotificare.Anunt,
                    $"Anunț la acțiunea „{actiune.Titlu}”: {text}", $"/a/{actiune.Slug}");
            }

            db.Jurnalizeaza(coordonatorId, OperatiiAudit.AnuntActiune, EntitatiAudit.Actiune, actiuneId,
                new { mesaj = text, notificari = destinatari.Count });

            await db.SaveChangesAsync(token);
            return destinatari.Count;
        }, ct);
    }
}
