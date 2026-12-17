using GreenLoot.Application.Common;
using GreenLoot.Application.Gamificare;
using GreenLoot.Application.Notificari;
using GreenLoot.Domain.Audit;
using GreenLoot.Domain.Entities;
using GreenLoot.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace GreenLoot.Application.PanouCoordonator;

public class PanouCoordonatorService(IGreenLootDbContext db, INotificariService notificari, FusOrar? fusOrar = null)
    : IPanouCoordonatorService
{
    private readonly FusOrar fus = fusOrar ?? FusOrar.Prestabilit;

    public async Task<IReadOnlyList<ActiuneCoordonatorDto>> ActiunileAsync(Guid coordonatorId, CancellationToken ct = default)
    {
        var actiuni = await db.Actiuni
            .AsNoTracking()
            .Where(a => a.CoordonatorId == coordonatorId)
            .OrderByDescending(a => a.Inceput)
            .Select(a => new
            {
                a.Id,
                a.Slug,
                a.Titlu,
                Oras = a.Oras.Nume,
                a.Inceput,
                a.Sfarsit,
                a.NrLocuri,
                a.Status,
                a.MotivAnulare,
                a.AnulataLa,
                NrInscrisi = a.Inscrieri.Count(i =>
                    i.Status != StatusInscriere.RETRAS && i.Status != StatusInscriere.ANULAT)
            })
            .ToListAsync(ct);

        var respinse = actiuni
            .Where(a => a.Status == StatusActiune.RESPINSA)
            .Select(a => a.Id.ToString())
            .ToList();
        // motivul arătat la o acțiune respinsă e al deciziei din urmă a administratorului: a respingerii sau a retragerii
        var motive = await db.UltimeleMotiveAsync(InterogariJurnal.DeciziiAsupraActiunii, respinse, ct);

        var acum = DateTime.UtcNow;
        return actiuni.Select(a =>
        {
            var inceput = a.Inceput.LaUtc();
            var neinceputa = inceput > acum;
            return new ActiuneCoordonatorDto
            {
                Id = a.Id,
                Slug = a.Slug,
                Titlu = a.Titlu,
                Oras = a.Oras,
                Inceput = inceput,
                Sfarsit = a.Sfarsit.LaUtc(),
                NrLocuri = a.NrLocuri,
                NrInscrisi = a.NrInscrisi,
                Status = a.Status.ToString(),
                MotivRespingere = a.Status == StatusActiune.RESPINSA ? motive.GetValueOrDefault(a.Id.ToString()) : null,
                MotivAnulare = a.MotivAnulare?.ToString(),
                AnulataLa = a.AnulataLa?.LaUtc(),
                PoateModifica = a.Status is StatusActiune.PROPUSA or StatusActiune.RESPINSA
                                || (a.Status == StatusActiune.APROBATA && neinceputa),
                PoateAnula = a.Status == StatusActiune.APROBATA && neinceputa,
                PoateValida = a.Status == StatusActiune.DESFASURATA
            };
        }).ToList();
    }

    public async Task<RezultatAnulare> AnuleazaAsync(Guid actiuneId, Guid coordonatorId, string motiv,
        CancellationToken ct = default)
    {
        // doar numele din enum, nu și valorile numerice pe care le-ar accepta Enum.TryParse
        if (!Enum.GetNames<MotivAnulare>().Contains(motiv))
        {
            return RezultatAnulare.MotivInvalid();
        }
        var motivAnulare = Enum.Parse<MotivAnulare>(motiv);

        return await Tranzactii.CuReincercareAsync(db, async token =>
        {
            // rândul rămâne blocat până la commit, ca anularea să nu se suprapună cu jobul de statusuri
            var actiune = (await db.Actiuni
                    .FromSql($"SELECT * FROM actiune WHERE id = {actiuneId} FOR UPDATE")
                    .ToListAsync(token))
                .SingleOrDefault();

            var refuz = VerificaAnularea(actiune, coordonatorId);
            if (refuz is not null)
            {
                return refuz;
            }

            var acum = DateTime.UtcNow;
            actiune!.Status = StatusActiune.ANULATA;
            actiune.AnulataLa = acum;
            actiune.MotivAnulare = motivAnulare;

            // orele rămase până la început, pentru regula anulării târzii (raport, E12 și E13)
            var oreInainte = (int)Math.Floor((actiune.Inceput - acum).TotalHours);
            db.Jurnalizeaza(coordonatorId, OperatiiAudit.AnulareActiune, EntitatiAudit.Actiune, actiuneId,
                new { motiv, oreInainte });

            // înscrierile active se anulează odată cu acțiunea, ca voluntarii să se poată înscrie
            // mai departe la alte acțiuni din același interval, și fiecare primește o notificare (CR-1.1, SEC-15)
            var inscrieri = await db.Inscrieri
                .Where(i => i.ActiuneId == actiuneId && i.Status == StatusInscriere.INSCRIS)
                .ToListAsync(token);
            foreach (var inscriere in inscrieri)
            {
                inscriere.Status = StatusInscriere.ANULAT;
                notificari.Adauga(inscriere.VoluntarId, TipuriNotificare.ActiuneAnulata,
                    $"Acțiunea „{actiune.Titlu}” din data de {fus.InLocal(actiune.Inceput):dd.MM.yyyy HH:mm} a fost anulată de coordonator.",
                    $"/a/{actiune.Slug}");
            }

            await db.SaveChangesAsync(token);
            return RezultatAnulare.Ok();
        }, ct);
    }

    // pragurile rangurilor (raport, 3.5.9) vin din parametru_gamificare, ca și în v_scor_coordonator (CR-2.2);
    // dacă tabela nu are încă aceste valori, rămân cele din raport, ca panoul coordonatorului să nu cadă
    private const int PragSilvicultorImplicit = 60;
    private const int PragPazitorImplicit = 80;
    private const int ActiuniMinimeScorImplicit = 2;

    public async Task<ScorCoordonatorDto> ScorAsync(Guid coordonatorId, CancellationToken ct = default)
    {
        (int PragSilvicultor, int PragPazitor, int ActiuniMinimeScor) praguri;
        try
        {
            var p = await Parametri.IncarcaAsync(db, ct);
            praguri = (p.PragSilvicultor, p.PragPazitor, p.ActiuniMinimeScor);
        }
        catch (InvalidOperationException ex) when (ex.Message.StartsWith("Lipsește parametrul", StringComparison.Ordinal))
        {
            praguri = (PragSilvicultorImplicit, PragPazitorImplicit, ActiuniMinimeScorImplicit);
        }

        var s = await db.ScoruriCoordonatori
            .AsNoTracking()
            .Where(x => x.CoordonatorId == coordonatorId)
            .FirstOrDefaultAsync(ct);

        if (s is null)
        {
            return new ScorCoordonatorDto
            {
                Scor = 50,
                Rang = nameof(RangCoordonator.NOU),
                ActiuniLipsa = praguri.ActiuniMinimeScor
            };
        }

        var (urmator, prag) = s.Rang switch
        {
            RangCoordonator.GRADINAR => (RangCoordonator.SILVICULTOR.ToString(), praguri.PragSilvicultor),
            RangCoordonator.SILVICULTOR => (RangCoordonator.PAZITOR.ToString(), praguri.PragPazitor),
            _ => ((string?)null, 0)
        };

        return new ScorCoordonatorDto
        {
            Scor = s.Scor,
            Rang = s.Rang.ToString(),
            NrActiuniValidate = s.NrActiuniValidate,
            NotaMedie = s.NotaMedie,
            NrNote = s.NrNote,
            Componente = new ComponenteScorDto
            {
                Feedback = s.Feedback,
                Prezenta = s.Prezenta,
                Promptitudine = s.Promptitudine,
                Revenire = s.Revenire,
                Volum = s.Volum
            },
            RangUrmator = urmator,
            PuncteLipsa = urmator is null ? null : Math.Max(prag - s.Scor, 1),
            ActiuniLipsa = s.Rang == RangCoordonator.NOU ? Math.Max(praguri.ActiuniMinimeScor - s.NrActiuniValidate, 1) : null
        };
    }

    private static RezultatAnulare? VerificaAnularea(Actiune? actiune, Guid coordonatorId)
    {
        if (actiune is null)
        {
            return RezultatAnulare.Negasit();
        }
        if (actiune.CoordonatorId != coordonatorId)
        {
            return RezultatAnulare.Interzis();
        }
        if (actiune.Status == StatusActiune.ANULATA)
        {
            return RezultatAnulare.Conflict("Acțiunea a fost deja anulată.");
        }
        if (actiune.Status != StatusActiune.APROBATA)
        {
            return RezultatAnulare.Conflict("Doar o acțiune aprobată poate fi anulată.");
        }
        if (actiune.Inceput <= DateTime.UtcNow)
        {
            return RezultatAnulare.Conflict("Acțiunea a început deja și nu mai poate fi anulată.");
        }
        return null;
    }
}
