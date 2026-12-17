using GreenLoot.Application.Auth;
using GreenLoot.Application.Common;
using GreenLoot.Domain.Audit;
using GreenLoot.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace GreenLoot.Application.ContulMeu;

public class ContulMeuService(
    IGreenLootDbContext db,
    IConturiService conturi,
    IJwtTokenService tokenuri,
    IStareContActuala stareCont) : IContulMeuService
{
    // orașul de reședință decide bonusul Explorator la validare (raport, 3.5.3), deci se schimbă cel mult o dată la 30 de zile
    private static readonly TimeSpan IntervalSchimbareOras = TimeSpan.FromDays(30);

    // protecție la ghicirea parolei curente prin PUT /api/cont/parola (SEC-14): cel mult 5 încercări greșite
    // în 10 minute, per cont. Numărătoarea e în memoria API-ului, deci se pierde la repornirea lui.
    private const int MaximIncercariParolaGresita = 5;
    private static readonly TimeSpan FereastraIncercariParola = TimeSpan.FromMinutes(10);
    private static readonly LimitaIncercariParola IncercariParola =
        new(MaximIncercariParolaGresita, FereastraIncercariParola);

    public async Task<ContulMeuDto?> DateleAsync(Guid utilizatorId, CancellationToken ct = default)
    {
        var cont = await ContActivAsync(utilizatorId, ct);
        return cont is null ? null : await CaDtoAsync(cont, ct);
    }

    public async Task<RezultatContulMeu> ModificaAsync(Guid utilizatorId, ModificareContRequest cerere, CancellationToken ct = default)
    {
        var cont = await ContActivAsync(utilizatorId, ct);
        if (cont is null)
        {
            return RezultatContulMeu.ContInactiv();
        }

        var nume = cerere.Nume.Trim();
        var prenume = cerere.Prenume.Trim();
        var orasNou = cerere.OrasId != cont.OrasId;

        if (orasNou)
        {
            if (!await db.Orase.AnyAsync(o => o.Id == cerere.OrasId, ct))
            {
                return RezultatContulMeu.DateInvalide(nameof(ModificareContRequest.OrasId), ["Orașul ales nu există."]);
            }

            if (await OrasModificabilDinAsync(cont.Id, ct) is not null)
            {
                return RezultatContulMeu.DateInvalide(nameof(ModificareContRequest.OrasId),
                    ["Orașul de reședință se poate schimba o singură dată la 30 de zile."]);
            }
        }

        if (!orasNou && nume == cont.Nume && prenume == cont.Prenume)
        {
            return RezultatContulMeu.Reusit(await CaDtoAsync(cont, ct));
        }

        // intrarea din jurnal se salvează la același SaveChanges cu contul (UserManager folosește același DbContext)
        if (orasNou)
        {
            db.Jurnalizeaza(cont.Id, OperatiiAudit.ModificareOras, EntitatiAudit.Utilizator, cont.Id,
                new { deLa = cont.OrasId, la = cerere.OrasId });
        }

        var rezultat = await conturi.ModificaDateleAsync(cont.Id, nume, prenume, cerere.OrasId);
        if (!rezultat.Reusit)
        {
            return DinEroare(rezultat);
        }

        return RezultatContulMeu.Reusit(
            await CaDtoAsync(cont with { Nume = nume, Prenume = prenume, OrasId = cerere.OrasId }, ct));
    }

    public async Task<RezultatContulMeu> SchimbaParolaAsync(Guid utilizatorId, SchimbareParolaRequest cerere, CancellationToken ct = default)
    {
        var cont = await ContActivAsync(utilizatorId, ct);
        if (cont is null)
        {
            return RezultatContulMeu.ContInactiv();
        }

        if (cerere.ParolaNoua == cerere.ParolaCurenta)
        {
            return RezultatContulMeu.DateInvalide(nameof(SchimbareParolaRequest.ParolaNoua),
                ["Parola nouă trebuie să fie diferită de cea curentă."]);
        }

        // locul din cele cinci încercări se ia ÎNAINTE de verificarea parolei: cererile trimise odată
        // primesc rând pe rând un loc, iar cele rămase fără loc primesc 429 (prin handlerul global de
        // excepții) fără să se mai verifice vreo parolă; după cinci greșite se așteaptă până la capătul
        // ferestrei de 10 minute
        var acum = DateTime.UtcNow;
        if (IncercariParola.Rezerva(utilizatorId, acum) is DateTime reiaLa)
        {
            var asteptare = reiaLa - acum;
            var minute = Math.Max(1, (int)Math.Ceiling(asteptare.TotalMinutes));
            throw EroareRegulaAfaceri.PreaMulteCereri("Prea multe încercări cu parola curentă greșită. Încearcă din nou peste "
                + (minute == 1 ? "un minut" : $"{minute} minute") + ".", asteptare);
        }

        db.Jurnalizeaza(cont.Id, OperatiiAudit.SchimbareParola, EntitatiAudit.Utilizator, cont.Id);

        var schimbare = await conturi.SchimbaParolaAsync(cont.Id, cerere.ParolaCurenta, cerere.ParolaNoua);

        // locul se eliberează cât timp parola curentă a fost dovedită corectă, nu doar când schimbarea
        // reușește: o parolă nouă refuzată de reguli nu e o încercare de ghicire a celei curente
        if (schimbare.Refuz is not { Eroare: EroareModificareCont.ParolaCurentaGresita })
        {
            IncercariParola.Elibereaza(utilizatorId);
        }

        if (schimbare.Refuz is { } refuz)
        {
            return DinEroare(refuz);
        }

        // parola nouă a adus o ștampă nouă. Starea contului de după schimbare se scrie în cache, nu doar se
        // șterge cea veche: o citire pornită înainte de commit și terminată după ștergere ar putea-o pune pe
        // cea veche înapoi, iar atunci tokenul proaspăt din răspuns ar primi 401. Așa, din răspuns înainte,
        // tokenul de dinainte de schimbare e refuzat din prima cerere de după (celelalte sesiuni ale contului
        // se încheie aici), iar dispozitivul pe care s-a schimbat parola primește un token nou, cu ștampa de
        // acum, și rămâne autentificat
        stareCont.Scrie(utilizatorId, StareCont.Din(schimbare.Cont!));

        return RezultatContulMeu.ParolaSchimbata(tokenuri.Genereaza(schimbare.Cont!));
    }

    private async Task<ProfilCont?> ContActivAsync(Guid id, CancellationToken ct)
    {
        var cont = await conturi.ProfilContAsync(id, ct);
        return cont is { Status: StatusUtilizator.ACTIV } && cont.Rol != RolUtilizator.SISTEM ? cont : null;
    }

    private async Task<ContulMeuDto> CaDtoAsync(ProfilCont cont, CancellationToken ct)
    {
        var oras = await db.Orase
            .AsNoTracking()
            .Where(o => o.Id == cont.OrasId)
            .Select(o => new { o.Nume, Regiune = o.Regiune.Nume })
            .FirstOrDefaultAsync(ct);

        var institutie = cont.Rol == RolUtilizator.COORDONATOR
            ? await db.ProfiluriCoordonator
                .AsNoTracking()
                .Where(p => p.UtilizatorId == cont.Id)
                .Select(p => p.Institutie.Denumire)
                .FirstOrDefaultAsync(ct)
            : null;

        return new ContulMeuDto
        {
            Email = cont.Email,
            Nume = cont.Nume,
            Prenume = cont.Prenume,
            Rol = cont.Rol.ToString(),
            OrasId = cont.OrasId,
            Oras = oras?.Nume ?? "",
            Regiune = oras?.Regiune ?? "",
            Institutie = institutie,
            ConsimtamantLa = cont.ConsimtamantLa?.LaUtc(),
            CreatLa = cont.CreatLa.LaUtc(),
            OrasModificabilDin = await OrasModificabilDinAsync(cont.Id, ct)
        };
    }

    private async Task<DateTime?> OrasModificabilDinAsync(Guid id, CancellationToken ct)
    {
        var cheie = id.ToString();
        var ultimele = await db.UltimeleDateAsync(OperatiiAudit.ModificareOras, [cheie], ct);

        return ultimele.TryGetValue(cheie, out var la) && la + IntervalSchimbareOras > DateTime.UtcNow
            ? la + IntervalSchimbareOras
            : (DateTime?)null;
    }

    private static RezultatContulMeu DinEroare(RezultatModificareCont rezultat) => rezultat.Eroare switch
    {
        EroareModificareCont.ParolaCurentaGresita => RezultatContulMeu.DateInvalide(
            nameof(SchimbareParolaRequest.ParolaCurenta), ["Parola curentă nu este corectă."]),
        EroareModificareCont.ParolaInvalida => RezultatContulMeu.DateInvalide(
            nameof(SchimbareParolaRequest.ParolaNoua), rezultat.Mesaje),
        EroareModificareCont.Conflict => RezultatContulMeu.Conflict(),
        EroareModificareCont.ContInexistent => RezultatContulMeu.ContInactiv(),
        _ => RezultatContulMeu.Respins(rezultat.Mesaje.Count > 0
            ? string.Join(" ", rezultat.Mesaje)
            : "Modificarea nu a putut fi salvată.")
    };
}
