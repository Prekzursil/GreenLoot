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

public class ActiuniCoordonatorService(IGreenLootDbContext db, INotificariService notificari, FusOrar? fusOrar = null)
    : IActiuniCoordonatorService
{
    private readonly FusOrar fus = fusOrar ?? FusOrar.Prestabilit;

    public async Task<RezultatActiune<RaspunsActiune>> CreeazaAsync(
        Guid coordonatorId, ActiuneRequest cerere, CancellationToken ct)
    {
        // verific statusul din baza de date, nu doar rolul din token; din aceeași interogare iau și permisiunea de
        // a publica direct, ca decizia de mai jos să nu aibă un drum în plus până la baza de date
        var profilAprobat = await db.ProfiluriCoordonator
            .Where(p => p.UtilizatorId == coordonatorId && p.StatusCerere == StatusCerereCoordonator.APROBAT)
            .Select(p => new { p.PoatePublicaDirect })
            .FirstOrDefaultAsync(ct);
        if (profilAprobat is null)
            return RezultatActiune<RaspunsActiune>.Interzis("Contul tău de coordonator nu este aprobat.");

        Normalizeaza(cerere);
        var erori = await ValideazaAsync(cerere, null, ct);
        if (erori.Count > 0)
            return RezultatActiune<RaspunsActiune>.Invalid(erori);

        var oras = await db.Orase.SingleAsync(o => o.Id == cerere.OrasId, ct);

        // acțiunea se publică direct, fără moderare, numai când coordonatorul are amândouă: permisiunea dată
        // explicit de administrator și rangul „Păzitor al pădurii” (raport, 3.5.9; CF-A02; găsirea R-31);
        // altfel trimite propunerea, ca orice coordonator
        var publicareDirecta = ReguliPublicareDirecta.Permite(
            profilAprobat.PoatePublicaDirect, await AreRangPazitorAsync(coordonatorId, ct));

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
            Status = publicareDirecta ? StatusActiune.APROBATA : StatusActiune.PROPUSA,
            // ziua din slug e ziua de început în fusul orar al aplicației, nu în UTC
            Slug = await GenereazaSlugAsync(cerere.Titlu, oras.Nume, fus.InLocal(cerere.Inceput), ct),
            SecretQr = Convert.ToHexString(RandomNumberGenerator.GetBytes(32))
        };

        foreach (var materialId in cerere.MaterialeIds.Distinct())
            actiune.Materiale.Add(new ActiuneMaterial { MaterialId = materialId });

        // propunerea intră în jurnalul de audit odată cu acțiunea (SEC-06)
        db.Jurnalizeaza(coordonatorId, OperatiiAudit.PropunereActiune, EntitatiAudit.Actiune, actiune.Id,
            new { titlu = actiune.Titlu, inceput = actiune.Inceput, sfarsit = actiune.Sfarsit, status = actiune.Status.ToString() });

        // publicarea directă e o excepție de la moderare, deci se vede și separat în jurnal
        if (publicareDirecta)
        {
            db.Jurnalizeaza(coordonatorId, OperatiiAudit.PublicareDirectaActiune, EntitatiAudit.Actiune, actiune.Id,
                new { rang = RangCoordonator.PAZITOR.ToString() });
        }

        db.Actiuni.Add(actiune);
        await db.SaveChangesAsync(ct);

        return RezultatActiune<RaspunsActiune>.Ok(Raspuns(actiune));
    }

    public async Task<RezultatActiune<RaspunsActiune>> ModificaAsync(
        Guid coordonatorId, Guid actiuneId, ActiuneRequest cerere, CancellationToken ct)
    {
        // rândul acțiunii se blochează până la salvare, ca la celelalte scrieri ale ei: numărul celor
        // înscriși, suprapunerea înscrierilor și starea se citesc abia după ce o înscriere în curs a
        // terminat (CR-1.5, SEC-06); la o eroare trecătoare totul se reia cu contextul curat
        return await Tranzactii.CuReincercareAsync(db, async token =>
        {
            var actiune = (await db.Actiuni
                    .FromSql($"SELECT * FROM actiune WHERE id = {actiuneId} FOR UPDATE")
                    .Include(a => a.Materiale)
                    .ToListAsync(token))
                .SingleOrDefault();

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
            var erori = await ValideazaAsync(cerere, actiune.Id, token);
            if (erori.Count > 0)
                return RezultatActiune<RaspunsActiune>.Invalid(erori);

            var oras = await db.Orase.SingleAsync(o => o.Id == cerere.OrasId, token);

            // câmpurile care se schimbă, pentru jurnalul de audit (SEC-06)
            var materialeNoi = cerere.MaterialeIds.Distinct().ToList();
            var campuri = new List<string>();
            if (actiune.Titlu != cerere.Titlu) campuri.Add(nameof(ActiuneRequest.Titlu));
            if (actiune.OrasId != oras.Id) campuri.Add(nameof(ActiuneRequest.OrasId));
            if (actiune.Descriere != (cerere.Descriere ?? "")) campuri.Add(nameof(ActiuneRequest.Descriere));
            if (actiune.Instructiuni != cerere.Instructiuni) campuri.Add(nameof(ActiuneRequest.Instructiuni));
            if (actiune.Echipament != cerere.Echipament) campuri.Add(nameof(ActiuneRequest.Echipament));
            if (actiune.Tinuta != cerere.Tinuta) campuri.Add(nameof(ActiuneRequest.Tinuta));
            if (actiune.Lat != (cerere.Lat ?? oras.Lat) || actiune.Lng != (cerere.Lng ?? oras.Lng)) campuri.Add("punctDeIntalnire");
            if (actiune.Inceput != cerere.Inceput || actiune.Sfarsit != cerere.Sfarsit) campuri.Add("program");
            if (actiune.NrLocuri != cerere.NrLocuri) campuri.Add(nameof(ActiuneRequest.NrLocuri));
            if (!actiune.Materiale.Select(m => m.MaterialId).Order().SequenceEqual(materialeNoi.Order()))
                campuri.Add(nameof(ActiuneRequest.MaterialeIds));

            // valorile de dinainte, pentru notificarea voluntarilor înscriși la o acțiune publicată
            var publicata = actiune.Status == StatusActiune.APROBATA;
            var programVechi = (actiune.Inceput, actiune.Sfarsit);
            var punctVechi = (actiune.OrasId, actiune.Lat, actiune.Lng);

            // la o acțiune publicată, reprogramarea nu poate lăsa un voluntar înscris cu două înscrieri care se
            // suprapun: aceeași regulă ca la înscriere (CR-1.5, SEC-06)
            if (publicata && programVechi != (cerere.Inceput, cerere.Sfarsit)
                && await AreInscrieriSuprapuseAsync(actiune.Id, cerere.Inceput, cerere.Sfarsit, token))
            {
                return RezultatActiune<RaspunsActiune>.Conflict(
                    "Acțiunea nu poate fi reprogramată: un voluntar înscris are deja o înscriere care se suprapune cu noul interval.");
            }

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

            var deSters = actiune.Materiale.Where(m => !materialeNoi.Contains(m.MaterialId)).ToList();
            db.ActiuniMateriale.RemoveRange(deSters);
            foreach (var materialId in materialeNoi.Where(id => actiune.Materiale.All(m => m.MaterialId != id)))
                db.ActiuniMateriale.Add(new ActiuneMaterial { ActiuneId = actiune.Id, MaterialId = materialId });

            // o acțiune respinsă și corectată se retrimite la moderare
            if (actiune.Status == StatusActiune.RESPINSA)
            {
                actiune.Status = StatusActiune.PROPUSA;
                db.Jurnalizeaza(coordonatorId, OperatiiAudit.RetrimitereActiune, EntitatiAudit.Actiune, actiune.Id);
            }

            // orice modificare intră în jurnalul de audit, inclusiv la o acțiune aprobată, care rămâne aprobată (SEC-06)
            db.Jurnalizeaza(coordonatorId, OperatiiAudit.ModificareActiune, EntitatiAudit.Actiune, actiune.Id,
                new
                {
                    status = actiune.Status.ToString(),
                    campuri,
                    inceput = actiune.Inceput,
                    sfarsit = actiune.Sfarsit,
                    nrLocuri = actiune.NrLocuri
                });

            // la o acțiune publicată, voluntarii înscriși află din notificare că programul sau punctul
            // de întâlnire s-a schimbat; notificarea se salvează odată cu modificarea
            if (publicata)
            {
                var schimbari = new List<string>();
                if (programVechi != (actiune.Inceput, actiune.Sfarsit))
                    schimbari.Add($"noul program este {fus.InLocal(actiune.Inceput):dd.MM.yyyy HH:mm}–{fus.InLocal(actiune.Sfarsit):dd.MM.yyyy HH:mm}");
                if (punctVechi != (actiune.OrasId, actiune.Lat, actiune.Lng))
                    schimbari.Add("punctul de întâlnire a fost schimbat");

                if (schimbari.Count > 0)
                {
                    var voluntari = await db.Inscrieri
                        .Where(i => i.ActiuneId == actiune.Id && i.Status == StatusInscriere.INSCRIS)
                        .Select(i => i.VoluntarId)
                        .ToListAsync(token);

                    foreach (var voluntarId in voluntari)
                    {
                        notificari.Adauga(voluntarId, TipuriNotificare.ActiuneModificata,
                            $"Acțiunea „{actiune.Titlu}” la care ești înscris a fost modificată: {string.Join(" și ", schimbari)}.",
                            $"/a/{actiune.Slug}");
                    }
                }
            }

            await db.SaveChangesAsync(token);

            return RezultatActiune<RaspunsActiune>.Ok(Raspuns(actiune));
        }, ct);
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

    private void Normalizeaza(ActiuneRequest c)
    {
        // „materialeIds”: null nu trebuie să ducă la o eroare de server (CR-1.4)
        c.MaterialeIds ??= [];
        c.Titlu = c.Titlu?.Trim() ?? "";
        c.Descriere = c.Descriere?.Trim();
        c.Echipament = c.Echipament?.Trim();
        c.Tinuta = c.Tinuta?.Trim();
        c.Instructiuni = c.Instructiuni?.Trim();
        // ora fără offset e în fusul orar al aplicației (Europe/Bucharest); cea cu offset sau în UTC se păstrează
        c.Inceput = fus.InUtc(c.Inceput);
        c.Sfarsit = fus.InUtc(c.Sfarsit);
    }

    private async Task<Dictionary<string, string[]>> ValideazaAsync(
        ActiuneRequest c, Guid? actiuneId, CancellationToken ct)
    {
        // cheile sunt numele câmpurilor din formular, ca erorile să apară sub câmpul potrivit
        var erori = new Dictionary<string, string[]>();

        // textele lungi au o limită, ca o acțiune să nu umple baza de date și paginile publice (SEC-05)
        void Text(string? valoare, string camp, string nume)
        {
            if (valoare?.Length > LimiteActiune.TextLung)
                erori[camp] = [$"{nume} poate avea cel mult {LimiteActiune.TextLung} de caractere."];
        }

        if (c.Titlu.Length == 0)
            erori["titlu"] = ["Titlul este obligatoriu."];
        else if (c.Titlu.Length > LimiteActiune.Titlu)
            erori["titlu"] = [$"Titlul poate avea cel mult {LimiteActiune.Titlu} de caractere."];

        Text(c.Descriere, "descriere", "Descrierea");
        Text(c.Instructiuni, "instructiuni", "Instrucțiunile");
        Text(c.Echipament, "echipament", "Echipamentul");
        Text(c.Tinuta, "tinuta", "Ținuta");

        if (!await db.Orase.AnyAsync(o => o.Id == c.OrasId, ct))
            erori["orasId"] = ["Alege un oraș din listă."];

        if (c.Inceput <= DateTime.UtcNow)
            erori["inceput"] = ["Data de început trebuie să fie în viitor."];

        if (c.Sfarsit <= c.Inceput)
            erori["sfarsit"] = ["Sfârșitul trebuie să fie după început."];
        else if ((c.Sfarsit - c.Inceput).TotalHours is < LimiteActiune.DurataMinimaOre or > LimiteActiune.DurataMaximaOre)
            erori["sfarsit"] = [$"Acțiunea durează între {LimiteActiune.DurataMinimaOre} și {LimiteActiune.DurataMaximaOre} de ore."];

        if (c.NrLocuri is < LimiteActiune.LocuriMinim or > LimiteActiune.LocuriMaxim)
        {
            erori["nrLocuri"] = [$"Numărul de locuri trebuie să fie între {LimiteActiune.LocuriMinim} și {LimiteActiune.LocuriMaxim}."];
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

    // rangul coordonatorului e cel din view-ul de scor (v_scor_coordonator), ca în PanouCoordonatorService:
    // pragurile le aplică view-ul, din parametru_gamificare, cu valorile din raport (80 pentru „Păzitor al pădurii”)
    // când rândul lipsește; un coordonator fără rând în view e „Nou”
    private async Task<bool> AreRangPazitorAsync(Guid coordonatorId, CancellationToken ct) =>
        await db.ScoruriCoordonatori.AsNoTracking()
            .Where(x => x.CoordonatorId == coordonatorId)
            .Select(x => (RangCoordonator?)x.Rang)
            .FirstOrDefaultAsync(ct) == RangCoordonator.PAZITOR;

    private Task<int> NrInscrisiAsync(Guid actiuneId, CancellationToken ct) =>
        db.Inscrieri.CountAsync(i => i.ActiuneId == actiuneId && i.Status == StatusInscriere.INSCRIS, ct);

    // true dacă vreun voluntar înscris la acțiune are o altă înscriere activă (nu la o acțiune anulată)
    // care se suprapune cu intervalul dat
    private Task<bool> AreInscrieriSuprapuseAsync(Guid actiuneId, DateTime inceput, DateTime sfarsit, CancellationToken ct) =>
        db.Inscrieri.AnyAsync(i => i.ActiuneId == actiuneId
                                   && i.Status == StatusInscriere.INSCRIS
                                   && db.Inscrieri.Any(alta => alta.VoluntarId == i.VoluntarId
                                                               && alta.ActiuneId != actiuneId
                                                               && (alta.Status == StatusInscriere.INSCRIS
                                                                   || alta.Status == StatusInscriere.PREZENT_NEVALIDAT)
                                                               && alta.Actiune.Status != StatusActiune.ANULATA
                                                               && alta.Actiune.Inceput < sfarsit
                                                               && inceput < alta.Actiune.Sfarsit), ct);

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