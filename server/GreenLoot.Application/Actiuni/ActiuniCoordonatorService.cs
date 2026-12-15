using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using GreenLoot.Application.Common;
using GreenLoot.Application.Notificari;
using GreenLoot.Domain.Audit;
using GreenLoot.Domain.Entities;
using GreenLoot.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace GreenLoot.Application.Actiuni;

public interface IActiuniCoordonatorService
{
    Task<RezultatActiune<RaspunsActiune>> CreeazaAsync(Guid coordonatorId, ActiuneRequest cerere, CancellationToken ct);
    Task<RezultatActiune<RaspunsActiune>> ModificaAsync(Guid coordonatorId, Guid actiuneId, ActiuneRequest cerere, CancellationToken ct);
    Task<RezultatActiune<ActiuneFormularDto>> PentruFormularAsync(Guid coordonatorId, Guid actiuneId, CancellationToken ct);
    Task<List<MaterialDto>> MaterialeAsync(CancellationToken ct);
}

public class ActiuniCoordonatorService(IGreenLootDbContext db, INotificariService notificari) : IActiuniCoordonatorService
{
    // retrimiterea unei acțiuni respinse; constanta o mut în OperatiiAudit după ce intră W10
    private const string RetrimitereActiune = "RETRIMITERE_ACTIUNE";
    public async Task<RezultatActiune<RaspunsActiune>> CreeazaAsync(
        Guid coordonatorId, ActiuneRequest cerere, CancellationToken ct)
    {
        // verific statusul din baza de date, nu doar rolul din token
        var aprobat = await db.ProfiluriCoordonator.AnyAsync(
            p => p.UtilizatorId == coordonatorId && p.StatusCerere == StatusCerereCoordonator.APROBAT, ct);
        if (!aprobat)
            return RezultatActiune<RaspunsActiune>.Interzis("Contul tău de coordonator nu este aprobat.");

        Normalizeaza(cerere);
        var erori = await ValideazaAsync(cerere, null, ct);
        if (erori.Count > 0)
            return RezultatActiune<RaspunsActiune>.Invalid(erori);

        var oras = await db.Orase.SingleAsync(o => o.Id == cerere.OrasId, ct);

        var actiune = new Actiune
        {
            CoordonatorId = coordonatorId,
            OrasId = oras.Id,
            Titlu = cerere.Titlu,
            Descriere = cerere.Descriere ?? "",
            Instructiuni = cerere.Instructiuni,
            Echipament = cerere.Echipament,
            Tinuta = cerere.Tinuta,
            Lat = cerere.Lat ?? oras.Lat,
            Lng = cerere.Lng ?? oras.Lng,
            Inceput = cerere.Inceput,
            Sfarsit = cerere.Sfarsit,
            NrLocuri = cerere.NrLocuri,
            Status = StatusActiune.PROPUSA,
            Slug = await GenereazaSlugAsync(cerere.Titlu, oras.Nume, cerere.Inceput, ct),
            SecretQr = Convert.ToHexString(RandomNumberGenerator.GetBytes(32))
        };

        foreach (var materialId in cerere.MaterialeIds.Distinct())
            actiune.Materiale.Add(new ActiuneMaterial { MaterialId = materialId });

        db.Actiuni.Add(actiune);
        await db.SaveChangesAsync(ct);

        return RezultatActiune<RaspunsActiune>.Ok(Raspuns(actiune));
    }

    public async Task<RezultatActiune<RaspunsActiune>> ModificaAsync(
        Guid coordonatorId, Guid actiuneId, ActiuneRequest cerere, CancellationToken ct)
    {
        var actiune = await db.Actiuni
            .Include(a => a.Materiale)
            .SingleOrDefaultAsync(a => a.Id == actiuneId, ct);

        if (actiune is null)
            return RezultatActiune<RaspunsActiune>.Negasita();

        if (actiune.CoordonatorId != coordonatorId)
            return RezultatActiune<RaspunsActiune>.Interzis("Nu poți modifica acțiunea altui coordonator.");

        if (actiune.Status is not (StatusActiune.PROPUSA or StatusActiune.RESPINSA or StatusActiune.APROBATA))
            return RezultatActiune<RaspunsActiune>.Conflict(
                "Acțiunea nu mai poate fi modificată în starea în care se află.");


        // o acțiune aprobată care a început nu se mai modifică
        if (actiune.Status == StatusActiune.APROBATA && actiune.Inceput <= DateTime.UtcNow)
            return RezultatActiune<RaspunsActiune>.Conflict(
                "Acțiunea a început deja și nu mai poate fi modificată.");

        Normalizeaza(cerere);
        var erori = await ValideazaAsync(cerere, actiune.Id, ct);
        if (erori.Count > 0)
            return RezultatActiune<RaspunsActiune>.Invalid(erori);

        var oras = await db.Orase.SingleAsync(o => o.Id == cerere.OrasId, ct);

        var eraAprobata = actiune.Status == StatusActiune.APROBATA;
        var inceputVechi = actiune.Inceput;
        var sfarsitVechi = actiune.Sfarsit;

        actiune.Titlu = cerere.Titlu;
        actiune.OrasId = oras.Id;
        actiune.Descriere = cerere.Descriere ?? "";
        actiune.Instructiuni = cerere.Instructiuni;
        actiune.Echipament = cerere.Echipament;
        actiune.Tinuta = cerere.Tinuta;
        actiune.Lat = cerere.Lat ?? oras.Lat;
        actiune.Lng = cerere.Lng ?? oras.Lng;
        actiune.Inceput = cerere.Inceput;
        actiune.Sfarsit = cerere.Sfarsit;
        actiune.NrLocuri = cerere.NrLocuri;

        // slug-ul rămâne la fel, ca să nu se strice linkurile deja trimise

        var materialeNoi = cerere.MaterialeIds.Distinct().ToList();
        var deSters = actiune.Materiale.Where(m => !materialeNoi.Contains(m.MaterialId)).ToList();
        db.ActiuniMateriale.RemoveRange(deSters);
        foreach (var materialId in materialeNoi.Where(id => actiune.Materiale.All(m => m.MaterialId != id)))
            db.ActiuniMateriale.Add(new ActiuneMaterial { ActiuneId = actiune.Id, MaterialId = materialId });

        // o acțiune respinsă și corectată se retrimite la moderare
        if (actiune.Status == StatusActiune.RESPINSA)
        {
            actiune.Status = StatusActiune.PROPUSA;
            db.Jurnalizeaza(coordonatorId, RetrimitereActiune, EntitatiAudit.Actiune, actiune.Id);
        }

        // înscrișii află că acțiunea aprobată s-a schimbat; pe e-mail doar dacă s-a mutat data sau ora
        if (eraAprobata)
        {
            var oraSchimbata = actiune.Inceput != inceputVechi || actiune.Sfarsit != sfarsitVechi;
            var inscrisi = await db.Inscrieri
                .Where(i => i.ActiuneId == actiune.Id && i.Status == StatusInscriere.INSCRIS)
                .Select(i => i.VoluntarId)
                .ToListAsync(ct);
            foreach (var voluntarId in inscrisi)
            {
                notificari.Adauga(voluntarId, TipNotificare.ActiuneModificata,
                    oraSchimbata
                        ? $"Organizatorul a schimbat data sau ora acțiunii „{actiune.Titlu}”. Verifică noile detalii."
                        : $"Organizatorul a actualizat detaliile acțiunii „{actiune.Titlu}”.",
                    $"/a/{actiune.Slug}", trimiteEmail: oraSchimbata);
            }
        }

        await db.SaveChangesAsync(ct);
        notificari.TrimiteEmailurile();

        return RezultatActiune<RaspunsActiune>.Ok(Raspuns(actiune));
    }

    public async Task<RezultatActiune<ActiuneFormularDto>> PentruFormularAsync(
        Guid coordonatorId, Guid actiuneId, CancellationToken ct)
    {
        var actiune = await db.Actiuni.AsNoTracking()
            .Include(a => a.Materiale)
            .SingleOrDefaultAsync(a => a.Id == actiuneId, ct);

        if (actiune is null)
            return RezultatActiune<ActiuneFormularDto>.Negasita();

        if (actiune.CoordonatorId != coordonatorId)
            return RezultatActiune<ActiuneFormularDto>.Interzis("Nu poți vedea acțiunea altui coordonator.");

        var dto = new ActiuneFormularDto
        {
            Id = actiune.Id,
            Slug = actiune.Slug,
            Status = actiune.Status.ToString(),
            Titlu = actiune.Titlu,
            OrasId = actiune.OrasId,
            Descriere = actiune.Descriere,
            Inceput = actiune.Inceput.LaUtc(),
            Sfarsit = actiune.Sfarsit.LaUtc(),
            NrLocuri = actiune.NrLocuri,
            MaterialeIds = actiune.Materiale.Select(m => m.MaterialId).ToList(),
            Echipament = actiune.Echipament,
            Tinuta = actiune.Tinuta,
            Instructiuni = actiune.Instructiuni,
            Lat = actiune.Lat,
            Lng = actiune.Lng,
            NrInscrisi = await NrInscrisiAsync(actiune.Id, ct)
        };

        if (actiune.Status == StatusActiune.RESPINSA)
            dto.MotivRespingere = await MotivRespingereAsync(actiune.Id, ct);

        return RezultatActiune<ActiuneFormularDto>.Ok(dto);
    }

    public Task<List<MaterialDto>> MaterialeAsync(CancellationToken ct) =>
        db.Materiale.AsNoTracking()
            .OrderBy(m => m.Id)
            .Select(m => new MaterialDto { Id = m.Id, Denumire = m.Denumire })
            .ToListAsync(ct);

    private static RaspunsActiune Raspuns(Actiune a) => new()
    {
        Id = a.Id,
        Slug = a.Slug,
        Status = a.Status.ToString()
    };

    private static void Normalizeaza(ActiuneRequest c)
    {
        c.Titlu = c.Titlu?.Trim() ?? "";
        c.Descriere = c.Descriere?.Trim();
        c.Echipament = c.Echipament?.Trim();
        c.Tinuta = c.Tinuta?.Trim();
        c.Instructiuni = c.Instructiuni?.Trim();
        c.Inceput = c.Inceput.ToUniversalTime();
        c.Sfarsit = c.Sfarsit.ToUniversalTime();
    }

    private async Task<Dictionary<string, string[]>> ValideazaAsync(
        ActiuneRequest c, Guid? actiuneId, CancellationToken ct)
    {
        // cheile sunt numele câmpurilor din formular, ca erorile să apară sub câmpul potrivit
        var erori = new Dictionary<string, string[]>();

        if (c.Titlu.Length == 0)
            erori["titlu"] = ["Titlul este obligatoriu."];
        else if (c.Titlu.Length > 120)
            erori["titlu"] = ["Titlul poate avea cel mult 120 de caractere."];

        if (!await db.Orase.AnyAsync(o => o.Id == c.OrasId, ct))
            erori["orasId"] = ["Alege un oraș din listă."];

        if (c.Inceput <= DateTime.UtcNow)
            erori["inceput"] = ["Data de început trebuie să fie în viitor."];

        if (c.Sfarsit <= c.Inceput)
            erori["sfarsit"] = ["Sfârșitul trebuie să fie după început."];

        if (c.NrLocuri <= 0)
        {
            erori["nrLocuri"] = ["Numărul de locuri trebuie să fie mai mare ca 0."];
        }
        else if (actiuneId is Guid id)
        {
            // la modificare nu putem coborî sub numărul celor deja înscriși
            var inscrisi = await NrInscrisiAsync(id, ct);
            if (c.NrLocuri < inscrisi)
                erori["nrLocuri"] = [$"Sunt deja {inscrisi} voluntari înscriși, nu poți coborî sub acest număr."];
        }

        var materialeIds = c.MaterialeIds.Distinct().ToList();
        if (materialeIds.Count == 0)
            erori["materialeIds"] = ["Alege cel puțin un material."];
        else if (await db.Materiale.CountAsync(m => materialeIds.Contains(m.Id), ct) != materialeIds.Count)
            erori["materialeIds"] = ["Unul dintre materiale nu există."];

        if (c.Lat is < -90 or > 90)
            erori["lat"] = ["Latitudinea trebuie să fie între -90 și 90."];
        if (c.Lng is < -180 or > 180)
            erori["lng"] = ["Longitudinea trebuie să fie între -180 și 180."];

        return erori;
    }

    private Task<int> NrInscrisiAsync(Guid actiuneId, CancellationToken ct) =>
        db.Inscrieri.CountAsync(i => i.ActiuneId == actiuneId && i.Status == StatusInscriere.INSCRIS, ct);

    // motivul scris de admin la respingere e în jurnalul de audit, în câmpul detalii
    private async Task<string?> MotivRespingereAsync(Guid actiuneId, CancellationToken ct)
    {
        var id = actiuneId.ToString();
        var detalii = await db.JurnalAudit.AsNoTracking()
            .Where(j => j.Operatie == OperatiiAudit.RespingereActiune
                        && j.Entitate == EntitatiAudit.Actiune
                        && j.EntitateId == id)
            .OrderByDescending(j => j.La)
            .Select(j => j.Detalii)
            .FirstOrDefaultAsync(ct);

        if (detalii is null) return null;

        try
        {
            using var doc = JsonDocument.Parse(detalii);
            return doc.RootElement.TryGetProperty("motiv", out var motiv) ? motiv.GetString() : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private async Task<string> GenereazaSlugAsync(string titlu, string oras, DateTime inceput, CancellationToken ct)
    {
        var baza = $"{Slugify(titlu)}-{Slugify(oras)}";
        // coloana slug are maxim 80 de caractere
        if (baza.Length > 65) baza = baza[..65].TrimEnd('-');

        var slug = $"{baza}-{inceput:ddMM}";
        var candidat = slug;
        var n = 2;
        while (await db.Actiuni.AnyAsync(a => a.Slug == candidat, ct))
            candidat = $"{slug}-{n++}";

        return candidat;
    }

    private static string Slugify(string text)
    {
        // scot diacriticele: ș devine s, ț devine t etc.
        var descompus = text.Normalize(NormalizationForm.FormD);
        var fara = new StringBuilder();
        foreach (var c in descompus)
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
                fara.Append(c);

        return Regex.Replace(fara.ToString().ToLowerInvariant(), "[^a-z0-9]+", "-").Trim('-');
    }
}