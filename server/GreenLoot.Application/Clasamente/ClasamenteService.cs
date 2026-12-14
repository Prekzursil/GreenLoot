using System.Globalization;
using GreenLoot.Application.Auth;
using GreenLoot.Application.Common;
using GreenLoot.Domain.Entities;
using GreenLoot.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace GreenLoot.Application.Clasamente;

public class ClasamenteService(IGreenLootDbContext db, IConturiService conturi) : IClasamenteService
{
    private const int ZileClasament = 30;
    private const int LocuriAfisateLiga = 10;

    public async Task<IReadOnlyList<RegiuneClasamentDto>> RegiuniAsync(Guid voluntarId, CancellationToken ct = default)
    {
        var active = (await db.Regiuni
                .AsNoTracking()
                .Where(r => r.Activa)
                .Select(r => r.Id)
                .ToListAsync(ct))
            .ToHashSet();

        var randuri = await db.ClasamentRegiuni.AsNoTracking().ToListAsync(ct);

        var deLa = DateTime.UtcNow.AddDays(-ZileClasament);
        var actiuni30Zile = await db.Actiuni
            .AsNoTracking()
            .Where(a => a.Status == StatusActiune.VALIDATA && a.ValidataLa >= deLa)
            .GroupBy(a => a.Oras.RegiuneId)
            .Select(g => new { RegiuneId = g.Key, Numar = g.Count() })
            .ToDictionaryAsync(x => x.RegiuneId, x => x.Numar, ct);

        var regiuneaMea = await RegiuneaVoluntaruluiAsync(voluntarId, ct);

        return randuri
            .Where(r => active.Contains(r.RegiuneId))
            .OrderBy(r => r.RegiuneId)
            .Select(r => new RegiuneClasamentDto
            {
                RegiuneId = r.RegiuneId,
                Nume = r.Nume,
                EsteRegiuneaMea = r.RegiuneId == regiuneaMea,
                Scor = r.Scor,
                Xp30Zile = r.Xp30Zile,
                Voluntari30Zile = r.Voluntari30Zile,
                Actiuni30Zile = actiuni30Zile.GetValueOrDefault(r.RegiuneId),
                ObiectivKgAnual = r.ObiectivKgAnual,
                Kg12Luni = r.Kg12Luni,
                Actiuni12Luni = r.Actiuni12Luni,
                Voluntari12Luni = r.Voluntari12Luni,
                Procent = r.Procent
            })
            .ToList();
    }

    public async Task<LigaDto> LigaAsync(Guid voluntarId, CancellationToken ct = default)
    {
        // luna calendaristică în UTC, ca seria lunară; liga se resetează la 1 ale lunii
        var acum = DateTime.UtcNow;
        var inceputLuna = new DateTime(acum.Year, acum.Month, 1, 0, 0, 0, DateTimeKind.Utc);

        var voluntari = await db.ProfiluriVoluntar.AsNoTracking().Select(p => p.UtilizatorId).ToListAsync(ct);

        var xp = await db.TranzactiiPuncte
            .AsNoTracking()
            .Where(t => t.Moneda == MonedaPuncte.XP)
            .GroupBy(t => t.UtilizatorId)
            .Select(g => new
            {
                UtilizatorId = g.Key,
                Total = g.Sum(t => t.Valoare),
                Luna = g.Sum(t => t.CreataLa >= inceputLuna ? t.Valoare : 0)
            })
            .ToDictionaryAsync(x => x.UtilizatorId, ct);

        var niveluri = await db.Niveluri.AsNoTracking().OrderBy(n => n.XpMinim).ToListAsync(ct);

        int XpTotal(Guid id) => xp.TryGetValue(id, out var x) ? x.Total : 0;
        int XpLuna(Guid id) => xp.TryGetValue(id, out var x) ? x.Luna : 0;
        Nivel NivelPentru(int total) => niveluri.LastOrDefault(n => n.XpMinim <= total) ?? niveluri[0];

        // nivelul se calculează din XP-ul total, la fel ca în pagina de progres
        var nivel = NivelPentru(XpTotal(voluntarId));
        var colegi = voluntari
            .Where(id => id != voluntarId && NivelPentru(XpTotal(id)).Id == nivel.Id)
            .ToList();

        var date = await conturi.DateConturiAsync([.. colegi, voluntarId], ct);
        var inLiga = colegi
            .Where(id => date.TryGetValue(id, out var c) && c.Status == StatusUtilizator.ACTIV)
            .Append(voluntarId)
            .Select(id => new { Id = id, Xp = XpLuna(id) })
            .OrderByDescending(x => x.Xp)
            .ThenBy(x => x.Id)
            .ToList();

        // la XP egal, aceeași poziție (1, 2, 2, 4)
        var locuri = new List<LocLigaDto>(inLiga.Count);
        for (var i = 0; i < inLiga.Count; i++)
        {
            var pozitie = i > 0 && inLiga[i].Xp == inLiga[i - 1].Xp ? locuri[i - 1].Pozitie : i + 1;
            locuri.Add(new LocLigaDto
            {
                Pozitie = pozitie,
                Initiale = Initiale(date.GetValueOrDefault(inLiga[i].Id)),
                Xp = inLiga[i].Xp,
                EsteEu = inLiga[i].Id == voluntarId
            });
        }

        return new LigaDto
        {
            Nivel = nivel.Nume,
            InceputLuna = inceputLuna,
            NrVoluntari = locuri.Count,
            Primii = locuri.Take(LocuriAfisateLiga).ToList(),
            Eu = locuri.First(l => l.EsteEu)
        };
    }

    private static string Initiale(DateCont? cont)
    {
        static string Litera(string? text) =>
            string.IsNullOrWhiteSpace(text) ? "?" : $"{char.ToUpper(text.Trim()[0], CultureInfo.GetCultureInfo("ro-RO"))}.";

        return cont is null ? "?" : $"{Litera(cont.Prenume)} {Litera(cont.Nume)}";
    }

    private async Task<int?> RegiuneaVoluntaruluiAsync(Guid voluntarId, CancellationToken ct)
    {
        var date = await conturi.DateConturiAsync([voluntarId], ct);
        if (!date.TryGetValue(voluntarId, out var cont))
        {
            return null;
        }

        return await db.Orase
            .AsNoTracking()
            .Where(o => o.Id == cont.OrasId)
            .Select(o => (int?)o.RegiuneId)
            .FirstOrDefaultAsync(ct);
    }
}
