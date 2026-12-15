using GreenLoot.Application.Common;
using GreenLoot.Domain.Entities;   
using GreenLoot.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace GreenLoot.Application.Actiuni;

public interface IActiuniService
{
    Task<PaginaRezultate<ActiuneSumarDto>> ListaAsync(ActiuniFiltru filtru, CancellationToken ct);
    Task<ActiuniPeHartaDto> HartaAsync(ActiuniFiltru filtru, CancellationToken ct);
    Task<ActiuneDetaliiDto?> DetaliiAsync(string slug, Guid? voluntarId, CancellationToken ct);
}

public class ActiuniService(IGreenLootDbContext db) : IActiuniService
{
    private const int MaximPeHarta = 500;

    public async Task<PaginaRezultate<ActiuneSumarDto>> ListaAsync(ActiuniFiltru filtru, CancellationToken ct)
    {
        var interogare = Disponibile(filtru);

        var total = await interogare.CountAsync(ct);

        var elemente = await interogare
            .OrderBy(a => a.Inceput)
            .Skip((filtru.Pagina - 1) * filtru.DimensiunePagina)
            .Take(filtru.DimensiunePagina)
            .Select(a => new ActiuneSumarDto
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
                Organizatie = a.Coordonator.Institutie.Denumire
            })
            .ToListAsync(ct);

        foreach (var e in elemente)
        {
            e.Inceput = e.Inceput.LaUtc();
            e.Sfarsit = e.Sfarsit.LaUtc();
        }

        return new PaginaRezultate<ActiuneSumarDto>
        {
            Elemente = elemente,
            Total = total,
            Pagina = filtru.Pagina,
            DimensiunePagina = filtru.DimensiunePagina
        };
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