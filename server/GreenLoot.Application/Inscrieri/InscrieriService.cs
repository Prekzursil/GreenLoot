using GreenLoot.Application.Common;
using GreenLoot.Application.Evaluari;
using GreenLoot.Application.Joburi;
using GreenLoot.Application.Notificari;
using GreenLoot.Domain.Entities;
using GreenLoot.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace GreenLoot.Application.Inscrieri;

public interface IInscrieriService
{
    Task<RezultatInscriere> InscrieAsync(Guid actiuneId, Guid voluntarId, CancellationToken ct);
    Task<RezultatInscriere> RetrageAsync(Guid actiuneId, Guid voluntarId, CancellationToken ct);
    Task<InscrieriMeleDto> ActiunileMeleAsync(Guid voluntarId, CancellationToken ct);
}

public class InscrieriService(IGreenLootDbContext db, INotificariService notificari) : IInscrieriService
{
    public async Task<RezultatInscriere> InscrieAsync(Guid actiuneId, Guid voluntarId, CancellationToken ct)
    {
        var strategie = db.Database.CreateExecutionStrategy();

        return await strategie.ExecuteAsync(async () =>
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct);

            // 1. blochează rândul acțiunii: a doua înscriere simultană așteaptă aici
            var gasite = await db.Actiuni
                .FromSql($"SELECT * FROM actiune WHERE id = {actiuneId} FOR UPDATE")
                .ToListAsync(ct);
            var actiune = gasite.SingleOrDefault();
            if (actiune is null) return RezultatInscriere.Negasita();

            // 2. blochează profilul voluntarului
            var profil = await db.ProfiluriVoluntar
                .FromSql($"SELECT * FROM profil_voluntar WHERE utilizator_id = {voluntarId} FOR UPDATE")
                .ToListAsync(ct);
            if (profil.Count == 0)
                return RezultatInscriere.Conflict("Doar voluntarii se pot înscrie la acțiuni.");

            // 3. acțiunea e deschisă
            if (actiune.Status != StatusActiune.APROBATA || actiune.Inceput <= DateTime.UtcNow)
                return RezultatInscriere.Conflict("Înscrierile sunt închise pentru această acțiune.");

            // 4. înscrierea existentă la aceeași acțiune
            var existenta = await db.Inscrieri
                .SingleOrDefaultAsync(i => i.ActiuneId == actiuneId && i.VoluntarId == voluntarId, ct);
            if (existenta is not null && existenta.Status != StatusInscriere.RETRAS)
                return RezultatInscriere.Conflict("Ești deja înscris la această acțiune.");

            // 5. locuri libere
            var ocupate = await db.Inscrieri
                .CountAsync(i => i.ActiuneId == actiuneId && i.Status == StatusInscriere.INSCRIS, ct);
            if (ocupate >= actiune.NrLocuri)
                return RezultatInscriere.Conflict("Nu mai sunt locuri libere la această acțiune.");

            // 6. suprapunere cu alte înscrieri active
            var suprapusa = await db.Inscrieri
                .Where(i => i.VoluntarId == voluntarId
                    && i.ActiuneId != actiuneId
                    && (i.Status == StatusInscriere.INSCRIS || i.Status == StatusInscriere.PREZENT_NEVALIDAT)
                    && i.Actiune.Inceput < actiune.Sfarsit
                    && actiune.Inceput < i.Actiune.Sfarsit)
                .Select(i => i.Actiune.Titlu)
                .FirstOrDefaultAsync(ct);
            if (suprapusa is not null)
                return RezultatInscriere.Conflict($"Ești deja înscris la „{suprapusa}” în același interval.");

            // 7. scrierea: reînscriere sau înscriere nouă
            if (existenta is not null)
            {
                existenta.Status = StatusInscriere.INSCRIS;
                existenta.RetrasLa = null;
                existenta.InscrisLa = DateTime.UtcNow;
            }
            else
            {
                db.Inscrieri.Add(new Inscriere { ActiuneId = actiuneId, VoluntarId = voluntarId });
            }

            // confirmarea înscrierii (E2); reamintirea cu 24 h înainte o trimite jobul de statusuri
            notificari.Adauga(voluntarId, TipNotificare.InscriereConfirmata,
                actiune.Inceput - DateTime.UtcNow > ActualizareStatusuri.ReamintireInainte
                    ? $"Te-ai înscris la „{actiune.Titlu}”. Primești o reamintire cu o zi înainte."
                    : $"Te-ai înscris la „{actiune.Titlu}”. Acțiunea începe în mai puțin de 24 de ore.",
                $"/a/{actiune.Slug}");

            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);

            return RezultatInscriere.Ok("INSCRIS", actiune.NrLocuri - ocupate - 1);
        });
    }

    public async Task<RezultatInscriere> RetrageAsync(Guid actiuneId, Guid voluntarId, CancellationToken ct)
    {
        var inscriere = await db.Inscrieri
            .Include(i => i.Actiune)
            .SingleOrDefaultAsync(i => i.ActiuneId == actiuneId && i.VoluntarId == voluntarId, ct);

        if (inscriere is null)
        {
            var existaActiunea = await db.Actiuni.AnyAsync(a => a.Id == actiuneId, ct);
            return existaActiunea
                ? RezultatInscriere.Conflict("Nu ești înscris la această acțiune.")
                : RezultatInscriere.Negasita();
        }

        if (inscriere.Status != StatusInscriere.INSCRIS)
            return RezultatInscriere.Conflict("Nu ești înscris la această acțiune.");

        if (inscriere.Actiune.Inceput <= DateTime.UtcNow)
            return RezultatInscriere.Conflict("Acțiunea a început deja, nu te mai poți retrage.");

        inscriere.Status = StatusInscriere.RETRAS;
        inscriere.RetrasLa = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);

        var ocupate = await db.Inscrieri
            .CountAsync(i => i.ActiuneId == actiuneId && i.Status == StatusInscriere.INSCRIS, ct);

        return RezultatInscriere.Ok("RETRAS", inscriere.Actiune.NrLocuri - ocupate);
    }

    public async Task<InscrieriMeleDto> ActiunileMeleAsync(Guid voluntarId, CancellationToken ct)
    {
        var randuri = await db.Inscrieri.AsNoTracking()
            .Where(i => i.VoluntarId == voluntarId && i.Status != StatusInscriere.RETRAS)
            .OrderBy(i => i.Actiune.Inceput)
            .Select(i => new
            {
                InscriereId = i.Id,
                i.Status,
                i.InscrisLa,
                StatusActiune = i.Actiune.Status,
                i.Actiune.ValidataLa,
                i.Actiune.Id,
                i.Actiune.Slug,
                i.Actiune.Titlu,
                i.Actiune.OrasId,
                Oras = i.Actiune.Oras.Nume,
                RegiuneId = i.Actiune.Oras.RegiuneId,
                Regiune = i.Actiune.Oras.Regiune.Nume,
                i.Actiune.Inceput,
                i.Actiune.Sfarsit,
                i.Actiune.NrLocuri,
                Ocupate = i.Actiune.Inscrieri.Count(x => x.Status == StatusInscriere.INSCRIS),
                Materiale = i.Actiune.Materiale.Select(m => m.Material.Denumire).ToList(),
                Organizatie = i.Actiune.Coordonator.Institutie.Denumire
            })
            .ToListAsync(ct);

        var note = await db.Feedbackuri.AsNoTracking()
            .Where(f => f.Inscriere.VoluntarId == voluntarId)
            .ToDictionaryAsync(f => f.InscriereId, f => (int)f.Nota, ct);

        var acum = DateTime.UtcNow;
        var rezultat = new InscrieriMeleDto();

        foreach (var r in randuri)
        {
            var dto = new InscriereMeaDto
            {
                Id = r.Id,
                Slug = r.Slug,
                Titlu = r.Titlu,
                OrasId = r.OrasId,
                Oras = r.Oras,
                RegiuneId = r.RegiuneId,
                Regiune = r.Regiune,
                Inceput = r.Inceput.LaUtc(),
                Sfarsit = r.Sfarsit.LaUtc(),
                NrLocuri = r.NrLocuri,
                LocuriLibere = r.NrLocuri - r.Ocupate,
                Materiale = r.Materiale,
                Organizatie = r.Organizatie,
                Status = r.Status.ToString(),
                StatusActiune = r.StatusActiune.ToString(),
                InscrisLa = r.InscrisLa.LaUtc(),
                Eticheta = EtichetaPentru(r.Status, r.StatusActiune)
            };

            dto.NotaMea = note.TryGetValue(r.InscriereId, out var nota) ? (int?)nota : null;
            var panaLa = EvaluariService.EvaluarePanaLa(r.Status, r.ValidataLa);
            dto.PoateEvalua = dto.NotaMea is null && panaLa is not null && acum <= panaLa;
            dto.EvaluarePanaLa = dto.PoateEvalua ? panaLa : null;

            (dto.Sfarsit > acum ? rezultat.Viitoare : rezultat.Incheiate).Add(dto);
        }

        rezultat.Incheiate.Reverse();
        return rezultat;
    }
    // textul din „Acțiunile mele” se stabilește aici, nu în client
    private static string EtichetaPentru(StatusInscriere inscriere, StatusActiune actiune)
    {
        if (actiune == StatusActiune.ANULATA)
            return "Acțiune anulată";

        if (inscriere == StatusInscriere.INSCRIS
            && actiune is StatusActiune.DESFASURATA or StatusActiune.NEVALIDATA)
            return "În așteptarea validării";

        return inscriere switch
        {
            StatusInscriere.INSCRIS => "Înscris",
            StatusInscriere.PREZENT_NEVALIDAT => "Prezent, în așteptarea validării",
            StatusInscriere.VALIDAT => "Validat",
            StatusInscriere.ABSENT => "Absent",
            StatusInscriere.ANULAT => "Anulat",
            _ => inscriere.ToString()
        };
    }
}