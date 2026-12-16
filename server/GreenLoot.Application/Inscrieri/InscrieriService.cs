using GreenLoot.Application.Common;
using GreenLoot.Application.Evaluari;
using GreenLoot.Application.Notificari;
using GreenLoot.Domain.Audit;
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

public class InscrieriService(IGreenLootDbContext db, INotificariService notificari, FusOrar? fusOrar = null) : IInscrieriService
{
    private readonly FusOrar fus = fusOrar ?? FusOrar.Prestabilit;

    public Task<RezultatInscriere> InscrieAsync(Guid actiuneId, Guid voluntarId, CancellationToken ct) =>
        Tranzactii.CuReincercareAsync(db, async token =>
        {
            // 1. blochează rândul acțiunii: a doua înscriere simultană așteaptă aici
            var gasite = await db.Actiuni
                .FromSql($"SELECT * FROM actiune WHERE id = {actiuneId} FOR UPDATE")
                .ToListAsync(token);
            var actiune = gasite.SingleOrDefault();
            if (actiune is null) return RezultatInscriere.Negasita();

            // 2. blochează profilul voluntarului
            var profil = await db.ProfiluriVoluntar
                .FromSql($"SELECT * FROM profil_voluntar WHERE utilizator_id = {voluntarId} FOR UPDATE")
                .ToListAsync(token);
            if (profil.Count == 0)
                return RezultatInscriere.Conflict("Doar voluntarii se pot înscrie la acțiuni.");

            // 3. acțiunea e deschisă
            if (actiune.Status != StatusActiune.APROBATA || actiune.Inceput <= DateTime.UtcNow)
                return RezultatInscriere.Conflict("Înscrierile sunt închise pentru această acțiune.");

            // 4. înscrierea existentă la aceeași acțiune
            var existenta = await db.Inscrieri
                .SingleOrDefaultAsync(i => i.ActiuneId == actiuneId && i.VoluntarId == voluntarId, token);
            if (existenta is not null && existenta.Status != StatusInscriere.RETRAS)
                return RezultatInscriere.Conflict("Ești deja înscris la această acțiune.");

            // 5. locuri libere
            var ocupate = await db.Inscrieri
                .CountAsync(i => i.ActiuneId == actiuneId && i.Status == StatusInscriere.INSCRIS, token);
            if (ocupate >= actiune.NrLocuri)
                throw EroareRegulaAfaceri.Invalid("Nu mai sunt locuri libere la această acțiune.");

            // 6. suprapunere cu alte înscrieri active. PREZENT_NEVALIDAT și coloanele de check-in
            //    se folosesc abia în EPIC 2 (prezența prin QR); până atunci nu sunt scrise nicăieri.
            //    O înscriere la o acțiune anulată nu contează: este sau devine ANULAT (CR-1.1).
            var suprapusa = await db.Inscrieri
                .Where(i => i.VoluntarId == voluntarId
                    && i.ActiuneId != actiuneId
                    && (i.Status == StatusInscriere.INSCRIS || i.Status == StatusInscriere.PREZENT_NEVALIDAT)
                    && i.Actiune.Status != StatusActiune.ANULATA
                    && i.Actiune.Inceput < actiune.Sfarsit
                    && actiune.Inceput < i.Actiune.Sfarsit)
                .Select(i => i.Actiune.Titlu)
                .FirstOrDefaultAsync(token);
            if (suprapusa is not null)
                throw EroareRegulaAfaceri.Invalid($"Ești deja înscris la „{suprapusa}” în același interval.");

            // 7. scrierea: reînscriere sau înscriere nouă
            if (existenta is not null)
            {
                existenta.Status = StatusInscriere.INSCRIS;
                // retras_la nu se șterge la reînscriere: o retragere târzie din trecut rămâne înregistrată (SEC-15)
                existenta.InscrisLa = DateTime.UtcNow;
            }
            else
            {
                db.Inscrieri.Add(new Inscriere { ActiuneId = actiuneId, VoluntarId = voluntarId });
            }

            // înscrierea intră în jurnalul de audit, ca și retragerea (SEC-15)
            db.Jurnalizeaza(voluntarId, OperatiiAudit.InscriereActiune, EntitatiAudit.Actiune, actiuneId,
                new { reinscriere = existenta is not null });

            // confirmarea ajunge în clopoțel odată cu înscrierea (CF-V10)
            notificari.Adauga(voluntarId, TipuriNotificare.InscriereConfirmata,
                $"Te-ai înscris la acțiunea „{actiune.Titlu}” din data de {fus.InLocal(actiune.Inceput):dd.MM.yyyy HH:mm}.",
                $"/a/{actiune.Slug}");

            await db.SaveChangesAsync(token);

            return RezultatInscriere.Ok("INSCRIS", actiune.NrLocuri - ocupate - 1);
        }, ct);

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

        var acum = DateTime.UtcNow;
        if (inscriere.Actiune.Inceput <= acum)
            return RezultatInscriere.Conflict("Acțiunea a început deja, nu te mai poți retrage.");

        // retragerea cu mai puțin de 24 de ore înainte de început e permisă, dar se înregistrează
        // ca tardivă (RetrasLa rămâne în baza); punctele nu se schimbă la retragere
        var limitaTarzie = inscriere.Actiune.Inceput - TimeSpan.FromHours(24);
        var tarzie = acum > limitaTarzie;

        inscriere.Status = StatusInscriere.RETRAS;
        // retras_la nu se șterge la reînscriere, iar o retragere târzie deja înregistrată nu e acoperită
        // de una la timp: indicele de fiabilitate trebuie să o vadă în continuare (SEC-15)
        if (inscriere.RetrasLa is null || inscriere.RetrasLa <= limitaTarzie)
        {
            inscriere.RetrasLa = acum;
        }

        // retragerea intră în jurnalul de audit, cu mențiunea dacă a fost tardivă (SEC-15)
        db.Jurnalizeaza(voluntarId, OperatiiAudit.RetragereActiune, EntitatiAudit.Actiune, actiuneId,
            new { tarzie });

        await db.SaveChangesAsync(ct);

        var ocupate = await db.Inscrieri
            .CountAsync(i => i.ActiuneId == actiuneId && i.Status == StatusInscriere.INSCRIS, ct);

        return RezultatInscriere.Ok("RETRAS", inscriere.Actiune.NrLocuri - ocupate, tarzie);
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