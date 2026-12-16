using GreenLoot.Application.Auth;
using GreenLoot.Application.Common;
using GreenLoot.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace GreenLoot.Application.CoordonatoriApreciati;

// „Coordonatori apreciați în regiunea ta” (W02, raport 3.5.9): primii trei coordonatori cu rangul Silvicultor
// sau Păzitor al pădurii, din regiunea voluntarului. Scorul și rangul vin din v_scor_coordonator; regiunea
// unui coordonator se ia din acțiunile lui validate din ultimele 90 de zile, ca fereastra view-ului (după
// data de început a acțiunii). Regulile de alegere sunt în AlegereCoordonatoriApreciati.
public class CoordonatoriApreciatiService(IGreenLootDbContext db, IConturiService conturi) : ICoordonatoriApreciatiService
{
    public async Task<IReadOnlyList<CoordonatorApreciatDto>> ApreciatiAsync(Guid voluntarId, CancellationToken ct = default)
    {
        // regiunea voluntarului: cea a orașului din contul lui, ca la clasamentul regiunilor
        var dateleMele = await conturi.DateConturiAsync([voluntarId], ct);
        if (!dateleMele.TryGetValue(voluntarId, out var cont))
        {
            return [];
        }

        var regiuneaMea = await db.Orase
            .AsNoTracking()
            .Where(o => o.Id == cont.OrasId)
            .Select(o => (int?)o.RegiuneId)
            .FirstOrDefaultAsync(ct);
        if (regiuneaMea is not int regiune)
        {
            return [];
        }

        // scorul și rangul tuturor coordonatorilor aprobați; view-ul le calculează oricum pe toate
        var scoruri = await db.ScoruriCoordonatori
            .AsNoTracking()
            .Select(s => new { s.CoordonatorId, s.Rang, s.Scor })
            .ToListAsync(ct);
        var eligibili = scoruri
            .Where(s => AlegereCoordonatoriApreciati.EsteApreciat(s.Rang))
            .Select(s => new AlegereCoordonatoriApreciati.Candidat(s.CoordonatorId, s.Scor))
            .ToList();
        if (eligibili.Count == 0)
        {
            return [];
        }

        var iduri = eligibili.Select(e => e.CoordonatorId).ToArray();

        // unde și-au desfășurat acțiunile validate în ultimele 90 de zile, pe regiuni
        var deLa = DateTime.UtcNow.AddDays(-AlegereCoordonatoriApreciati.ZileFereastra);
        var peRegiuni = await db.Actiuni
            .AsNoTracking()
            .Where(a => a.Status == StatusActiune.VALIDATA && a.Inceput >= deLa
                        && EF.Constant(iduri).Contains(a.CoordonatorId))
            .GroupBy(a => new { a.CoordonatorId, a.Oras.RegiuneId })
            .Select(g => new { g.Key.CoordonatorId, g.Key.RegiuneId, Numar = g.Count() })
            .ToListAsync(ct);

        // doar coordonatorii cu contul activ pot apărea
        var date = await conturi.DateConturiAsync(iduri, ct);
        var activi = date.Where(kv => kv.Value.Status == StatusUtilizator.ACTIV).Select(kv => kv.Key).ToArray();

        var alesi = AlegereCoordonatoriApreciati.Alege(
            eligibili,
            peRegiuni.Select(p => new AlegereCoordonatoriApreciati.ActiuniPeRegiune(p.CoordonatorId, p.RegiuneId, p.Numar)),
            regiune,
            activi);
        if (alesi.Count == 0)
        {
            return [];
        }

        var iduriAlesi = alesi.Select(a => a.CoordonatorId).ToArray();
        // proiecția face LEFT JOIN în SQL către institutie; fără ea, ToDictionaryAsync încarcă doar
        // ProfilCoordonator și proprietatea de navigare Institutie rămâne null la evaluarea în memorie
        var institutii = await db.ProfiluriCoordonator
            .AsNoTracking()
            .Where(p => EF.Constant(iduriAlesi).Contains(p.UtilizatorId))
            .Select(p => new { p.UtilizatorId, Denumire = p.Institutie != null ? p.Institutie.Denumire : "" })
            .ToDictionaryAsync(p => p.UtilizatorId, p => p.Denumire, ct);
        var iduriOrase = iduriAlesi.Select(id => date[id].OrasId).Distinct().ToArray();
        var orase = await db.Orase
            .AsNoTracking()
            .Where(o => EF.Constant(iduriOrase).Contains(o.Id))
            .ToDictionaryAsync(o => o.Id, o => o.Nume, ct);
        var ranguri = scoruri.ToDictionary(s => s.CoordonatorId, s => s.Rang);

        return alesi.Select(a =>
        {
            var d = date[a.CoordonatorId];
            return new CoordonatorApreciatDto
            {
                Nume = d.Nume,
                Prenume = d.Prenume,
                Institutie = institutii.GetValueOrDefault(a.CoordonatorId, ""),
                Rang = ranguri[a.CoordonatorId].ToString(),
                Scor = a.Scor,
                Oras = orase.GetValueOrDefault(d.OrasId, "")
            };
        }).ToList();
    }
}
