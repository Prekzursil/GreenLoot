using GreenLoot.Application.Auth;
using GreenLoot.Application.Common;
using GreenLoot.Domain.Entities;   
using GreenLoot.Domain.Entities.Vederi;
using GreenLoot.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace GreenLoot.Application.Actiuni;

public interface IActiuniService
{
    Task<PaginaRezultate<ActiuneSumarDto>> ListaAsync(ActiuniFiltru filtru, Guid? utilizatorId, CancellationToken ct);
    Task<ActiuniPeHartaDto> HartaAsync(ActiuniFiltru filtru, CancellationToken ct);
    Task<ActiuneDetaliiDto?> DetaliiAsync(string slug, Guid? voluntarId, CancellationToken ct);
}

public class ActiuniService(IGreenLootDbContext db, IConturiService conturi) : IActiuniService
{
    private const int MaximPeHarta = 500;

    public async Task<PaginaRezultate<ActiuneSumarDto>> ListaAsync(ActiuniFiltru filtru, Guid? utilizatorId, CancellationToken ct)
    {
        var interogare = Disponibile(filtru);

        var total = await interogare.CountAsync(ct);
        var scoruri = await ScoruriAsync(ct);
        var ordonare = filtru.Ordonare ?? OrdonareActiuni.Relevanta;

        List<ActiuneSumarDto> elemente;
        if (ordonare == OrdonareActiuni.Data)
        {
            elemente = await CaSumar(interogare
                    .OrderBy(a => a.Inceput)
                    .Skip((filtru.Pagina - 1) * filtru.DimensiunePagina)
                    .Take(filtru.DimensiunePagina))
                .ToListAsync(ct);
        }
        else
        {
            // relevanța și distanța se calculează în memorie, pe acțiunile care trec de filtre
            var candidati = await interogare
                .Select(a => new OrdonareActiuni.Candidat(a.Id, a.Inceput, a.Lat, a.Lng, a.CoordonatorId))
                .ToListAsync(ct);
            var origine = utilizatorId is Guid id ? await OrasulUtilizatoruluiAsync(id, ct) : null;

            var iduri = OrdonareActiuni
                .Ordoneaza(candidati, ordonare, origine, scoruri.ToDictionary(x => x.Key, x => x.Value.Scor), DateTime.UtcNow)
                .Skip((filtru.Pagina - 1) * filtru.DimensiunePagina)
                .Take(filtru.DimensiunePagina)
                .ToList();

            var dupaId = (await CaSumar(interogare.Where(a => EF.Constant(iduri).Contains(a.Id))).ToListAsync(ct))
                .ToDictionary(e => e.Id);
            elemente = iduri.Where(dupaId.ContainsKey).Select(i => dupaId[i]).ToList();
        }

        foreach (var e in elemente)
        {
            e.Inceput = e.Inceput.LaUtc();
            e.Sfarsit = e.Sfarsit.LaUtc();
            e.ScorCoordonator = ScorScurt(scoruri, e.CoordonatorId);
        }

        return new PaginaRezultate<ActiuneSumarDto>
        {
            Elemente = elemente,
            Total = total,
            Pagina = filtru.Pagina,
            DimensiunePagina = filtru.DimensiunePagina
        };
    }

    private static IQueryable<ActiuneSumarDto> CaSumar(IQueryable<Actiune> interogare) =>
        interogare.Select(a => new ActiuneSumarDto
        {
            Id = a.Id,
            Slug = a.Slug,
            Titlu = a.Titlu,
            OrasId = a.OrasId,
            Oras = a.Oras.Nume,
            RegiuneId = a.Oras.RegiuneId,
            Regiune = a.Oras.Regiune.Nume,
            Inceput = a.Inceput,
            Sfarsit = a.Sfarsit,
            NrLocuri = a.NrLocuri,
            LocuriLibere = a.NrLocuri - a.Inscrieri.Count(i => i.Status == StatusInscriere.INSCRIS),
            Materiale = a.Materiale.Select(m => m.Material.Denumire).ToList(),
            Organizatie = a.Coordonator.Institutie.Denumire,
            CoordonatorId = a.CoordonatorId
        });

    // un rând pe coordonator aprobat; view-ul le calculează oricum pe toate
    private async Task<Dictionary<Guid, ScorCoordonator>> ScoruriAsync(CancellationToken ct) =>
        await db.ScoruriCoordonatori.AsNoTracking().ToDictionaryAsync(s => s.CoordonatorId, ct);

    private static ScorCoordonatorScurtDto ScorScurt(IReadOnlyDictionary<Guid, ScorCoordonator> scoruri, Guid coordonatorId) =>
        scoruri.TryGetValue(coordonatorId, out var s)
            ? new ScorCoordonatorScurtDto { Rang = s.Rang.ToString(), Scor = s.Scor, NotaMedie = s.NotaMedie, NrNote = s.NrNote }
            : new ScorCoordonatorScurtDto();

    private async Task<(double Lat, double Lng)?> OrasulUtilizatoruluiAsync(Guid utilizatorId, CancellationToken ct)
    {
        var date = await conturi.DateConturiAsync([utilizatorId], ct);
        if (!date.TryGetValue(utilizatorId, out var cont))
            return null;

        var oras = await db.Orase.AsNoTracking()
            .Where(o => o.Id == cont.OrasId)
            .Select(o => new { o.Lat, o.Lng })
            .FirstOrDefaultAsync(ct);
        return oras is null ? null : ((double)oras.Lat, (double)oras.Lng);
    }

    public async Task<ActiuniPeHartaDto> HartaAsync(ActiuniFiltru filtru, CancellationToken ct)
    {
        var interogare = Disponibile(filtru);

        var total = await interogare.CountAsync(ct);

        var elemente = await interogare
            .OrderBy(a => a.Inceput)
            .Take(MaximPeHarta)
            .Select(a => new ActiunePeHartaDto
            {
                Id = a.Id,
                Slug = a.Slug,
                Titlu = a.Titlu,
                OrasId = a.OrasId,
                Oras = a.Oras.Nume,
                RegiuneId = a.Oras.RegiuneId,
                Regiune = a.Oras.Regiune.Nume,
                Inceput = a.Inceput,
                Sfarsit = a.Sfarsit,
                Lat = a.Lat,
                Lng = a.Lng
            })
            .ToListAsync(ct);

        foreach (var e in elemente)
        {
            e.Inceput = e.Inceput.LaUtc();
            e.Sfarsit = e.Sfarsit.LaUtc();
        }

        return new ActiuniPeHartaDto { Elemente = elemente, Total = total };
    }

    // aceleași acțiuni ca în listă: aprobate, care nu au început încă, după filtrele alese
    private IQueryable<Actiune> Disponibile(ActiuniFiltru filtru)
    {
        var acum = DateTime.UtcNow;

        var interogare = db.Actiuni.AsNoTracking()
            .Where(a => a.Status == StatusActiune.APROBATA && a.Inceput > acum);

        if (filtru.RegiuneId is int regiuneId)
            interogare = interogare.Where(a => a.Oras.RegiuneId == regiuneId);

        if (filtru.OrasId is int orasId)
            interogare = interogare.Where(a => a.OrasId == orasId);

        if (filtru.DataDe is DateOnly de)
        {
            var deLa = de.ToDateTime(TimeOnly.MinValue);
            interogare = interogare.Where(a => a.Inceput >= deLa);
        }

        if (filtru.DataPana is DateOnly pana)
        {
            var panaLa = pana.AddDays(1).ToDateTime(TimeOnly.MinValue);
            interogare = interogare.Where(a => a.Inceput < panaLa);
        }

        return interogare;
    }

    public async Task<ActiuneDetaliiDto?> DetaliiAsync(string slug, Guid? voluntarId, CancellationToken ct)
    {
        
        var rezultat = await db.Actiuni.AsNoTracking()
            .Where(a => a.Slug == slug && a.Status != StatusActiune.PROPUSA && a.Status != StatusActiune.RESPINSA)
            .Select(a => new ActiuneDetaliiDto
            {
                Id = a.Id,
                Slug = a.Slug,
                Titlu = a.Titlu,
                OrasId = a.OrasId,
                Oras = a.Oras.Nume,
                RegiuneId = a.Oras.RegiuneId,
                Regiune = a.Oras.Regiune.Nume,
                Inceput = a.Inceput,
                Sfarsit = a.Sfarsit,
                NrLocuri = a.NrLocuri,
                LocuriLibere = a.NrLocuri - a.Inscrieri.Count(i => i.Status == StatusInscriere.INSCRIS),
                Materiale = a.Materiale.Select(m => m.Material.Denumire).ToList(),
                Organizatie = a.Coordonator.Institutie.Denumire,
                CoordonatorId = a.CoordonatorId,
                Descriere = a.Descriere,
                Instructiuni = a.Instructiuni,
                Echipament = a.Echipament,
                Tinuta = a.Tinuta,
                Lat = a.Lat,
                Lng = a.Lng
            })
            .FirstOrDefaultAsync(ct);

        if (rezultat is null) return null;

        var status = await db.Actiuni
        .Where(a => a.Id == rezultat.Id)
        .Select(a => a.Status)
        .FirstAsync(ct);
        rezultat.Status = status.ToString();

        rezultat.Inceput = rezultat.Inceput.LaUtc();
        rezultat.Sfarsit = rezultat.Sfarsit.LaUtc();

        var scor = await db.ScoruriCoordonatori.AsNoTracking()
            .Where(x => x.CoordonatorId == rezultat.CoordonatorId)
            .ToListAsync(ct);
        rezultat.ScorCoordonator = ScorScurt(scor.ToDictionary(x => x.CoordonatorId), rezultat.CoordonatorId);

        if (voluntarId is Guid v)
        {
            var statusInscriere = await db.Inscrieri
                .Where(i => i.ActiuneId == rezultat.Id && i.VoluntarId == v)
                .Select(i => (StatusInscriere?)i.Status)
                .FirstOrDefaultAsync(ct);
            rezultat.StatusInscriereMea = statusInscriere?.ToString();
        }

        return rezultat;
    }
}