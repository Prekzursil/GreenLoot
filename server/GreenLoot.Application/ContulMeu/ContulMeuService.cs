using GreenLoot.Application.Auth;
using GreenLoot.Application.Common;
using GreenLoot.Domain.Audit;
using GreenLoot.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace GreenLoot.Application.ContulMeu;

public class ContulMeuService(IGreenLootDbContext db, IConturiService conturi) : IContulMeuService
{
    // orașul de reședință decide bonusul Explorator la validare (raport, 3.5.3), deci se schimbă cel mult o dată la 30 de zile
    private static readonly TimeSpan IntervalSchimbareOras = TimeSpan.FromDays(30);

    // protecție la ghicirea parolei curente prin PUT /api/cont/parola (SEC-14): cel mult 5 încercări greșite
    // în 10 minute, per cont. Numărătoarea e în memoria API-ului, deci se pierde la repornirea lui.
    private const int MaximIncercariParolaGresita = 5;
    private static readonly TimeSpan FereastraIncercariParola = TimeSpan.FromMinutes(10);
    private static readonly object BlocareIncercari = new();
    private static readonly Dictionary<Guid, (int Numar, DateTime DeLa)> IncercariParolaGresita = [];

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
        if (RezervaIncercare(utilizatorId, acum) is DateTime reiaLa)
        {
            var minute = Math.Max(1, (int)Math.Ceiling((reiaLa - acum).TotalMinutes));
            throw EroareRegulaAfaceri.PreaMulteCereri("Prea multe încercări cu parola curentă greșită. Încearcă din nou peste "
                + (minute == 1 ? "un minut" : $"{minute} minute") + ".");
        }

        db.Jurnalizeaza(cont.Id, OperatiiAudit.SchimbareParola, EntitatiAudit.Utilizator, cont.Id);

        var rezultat = await conturi.SchimbaParolaAsync(cont.Id, cerere.ParolaCurenta, cerere.ParolaNoua);

        if (rezultat.Reusit)
        {
            // parola curentă a fost corectă: numărătoarea pornește de la zero
            lock (BlocareIncercari)
            {
                IncercariParolaGresita.Remove(utilizatorId);
            }
        }

        return rezultat.Reusit ? RezultatContulMeu.Reusit(null) : DinEroare(rezultat);
    }

    // ia un loc din cele MaximIncercariParolaGresita ale ferestrei de 10 minute (fereastra începe la
    // prima încercare greșită): null cât mai sunt locuri, altfel momentul de la care se eliberează
    private static DateTime? RezervaIncercare(Guid utilizatorId, DateTime acum)
    {
        lock (BlocareIncercari)
        {
            if (!IncercariParolaGresita.TryGetValue(utilizatorId, out var stare)
                || acum - stare.DeLa >= FereastraIncercariParola)
            {
                stare = (0, acum);
            }

            if (stare.Numar >= MaximIncercariParolaGresita)
            {
                return stare.DeLa + FereastraIncercariParola;
            }
            else
            {
                IncercariParolaGresita[utilizatorId] = (stare.Numar + 1, stare.DeLa);
                return null;
            }
        }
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
