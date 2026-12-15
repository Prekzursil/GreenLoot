using GreenLoot.Application.Actiuni;
using GreenLoot.Application.Common;
using GreenLoot.Application.Gamificare;
using GreenLoot.Domain.Entities;
using GreenLoot.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace GreenLoot.Application.Evaluari;

public class EvaluariService(IGreenLootDbContext db, IGamificareService gamificare) : IEvaluariService
{
    // raport, 3.5.9: o singură evaluare pe participare validată, în cel mult 14 zile de la validare
    public static readonly TimeSpan TermenEvaluare = TimeSpan.FromDays(14);

    public static DateTime? EvaluarePanaLa(StatusInscriere status, DateTime? validataLa) =>
        status == StatusInscriere.VALIDAT && validataLa is { } la ? la.LaUtc() + TermenEvaluare : (DateTime?)null;

    public async Task<RezultatActiune<EvaluareRaspuns>> EvalueazaAsync(
        Guid voluntarId, Guid actiuneId, EvaluareRequest cerere, CancellationToken ct = default)
    {
        var participare = await db.Inscrieri
            .AsNoTracking()
            .Where(i => i.ActiuneId == actiuneId && i.VoluntarId == voluntarId)
            .Select(i => new { i.Id, i.Status, i.Actiune.ValidataLa })
            .SingleOrDefaultAsync(ct);

        if (participare is null)
        {
            return await db.Actiuni.AnyAsync(a => a.Id == actiuneId, ct)
                ? RezultatActiune<EvaluareRaspuns>.Conflict("Poți evalua doar acțiunile la care ai participat.")
                : RezultatActiune<EvaluareRaspuns>.Negasita();
        }

        if (participare.Status is StatusInscriere.INSCRIS or StatusInscriere.PREZENT_NEVALIDAT)
        {
            return RezultatActiune<EvaluareRaspuns>.Conflict(
                "Poți evalua acțiunea după ce coordonatorul îți validează participarea.");
        }

        if (participare.Status != StatusInscriere.VALIDAT)
        {
            return RezultatActiune<EvaluareRaspuns>.Conflict(
                "Poți evalua doar acțiunile la care participarea ta a fost validată.");
        }

        if (await AEvaluatAsync(participare.Id, ct))
        {
            return RezultatActiune<EvaluareRaspuns>.Conflict("Ai evaluat deja această acțiune.");
        }

        if (EvaluarePanaLa(participare.Status, participare.ValidataLa) is not { } panaLa || DateTime.UtcNow > panaLa)
        {
            return RezultatActiune<EvaluareRaspuns>.Conflict(
                "Termenul de evaluare a trecut: acțiunea se poate evalua în cel mult 14 zile de la validare.");
        }

        var comentariu = string.IsNullOrWhiteSpace(cerere.Comentariu) ? null : cerere.Comentariu.Trim();

        // evaluarea și XP-ul se salvează împreună, la un singur SaveChanges (E10)
        db.Feedbackuri.Add(new Feedback
        {
            InscriereId = participare.Id,
            Nota = (short)cerere.Nota,
            Comentariu = comentariu,
            CreatLa = DateTime.UtcNow
        });
        await gamificare.AplicaFeedbackAsync(participare.Id, ct);

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            // două trimiteri simultane (indexul unic) sau termenul depășit chiar acum (triggerul)
            return RezultatActiune<EvaluareRaspuns>.Conflict(await AEvaluatAsync(participare.Id, ct)
                ? "Ai evaluat deja această acțiune."
                : "Evaluarea nu a putut fi salvată: termenul de 14 zile de la validare a trecut.");
        }

        var xp = await db.TranzactiiPuncte
            .Where(t => t.InscriereId == participare.Id
                && t.Motiv == MotivTranzactie.FEEDBACK
                && t.Moneda == MonedaPuncte.XP)
            .SumAsync(t => t.Valoare, ct);

        return RezultatActiune<EvaluareRaspuns>.Ok(new EvaluareRaspuns { Nota = cerere.Nota, Xp = xp });
    }

    private Task<bool> AEvaluatAsync(Guid inscriereId, CancellationToken ct) =>
        db.Feedbackuri.AsNoTracking().AnyAsync(f => f.InscriereId == inscriereId, ct);
}
