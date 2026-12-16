using GreenLoot.Application.Auth;
using GreenLoot.Application.Common;
using GreenLoot.Domain.Audit;
using GreenLoot.Domain.Entities;
using GreenLoot.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace GreenLoot.Application.CereriCoordonator;

public class CereriCoordonatorService(IGreenLootDbContext db, IConturiService conturi) : ICereriCoordonatorService
{
    public async Task<RezultatCerereCoordonator> TrimiteAsync(CerereCoordonatorRequest cerere, CancellationToken ct = default)
    {
        var erori = new Dictionary<string, string[]>();

        if (!cerere.ConsimtamantGdpr)
        {
            erori[nameof(CerereCoordonatorRequest.ConsimtamantGdpr)] = ["Consimțământul GDPR este obligatoriu."];
        }

        if (!await db.Orase.AnyAsync(o => o.Id == cerere.OrasId, ct))
        {
            erori[nameof(CerereCoordonatorRequest.OrasId)] = ["Orașul ales nu există."];
        }

        if (!await db.Institutii.AnyAsync(i => i.Id == cerere.InstitutieId, ct))
        {
            erori[nameof(CerereCoordonatorRequest.InstitutieId)] = ["Instituția aleasă nu există."];
        }

        if (erori.Count > 0)
        {
            return RezultatCerereCoordonator.DateInvalide(erori);
        }

        var email = cerere.Email.Trim();
        var contNou = new ContNou(
            Email: email,
            Nume: cerere.Nume.Trim(),
            Prenume: cerere.Prenume.Trim(),
            Rol: RolUtilizator.COORDONATOR,
            OrasId: cerere.OrasId,
            ConsimtamantLa: DateTime.UtcNow);

        // contul și profilul de coordonator se salvează într-o singură tranzacție, cu reîncercare la erorile
        // trecătoare ale bazei: la a doua încercare contextul e curățat, ca profilul adăugat în încercarea
        // eșuată să nu fie adăugat din nou (CR-1.3)
        return await Tranzactii.CuReincercareAsync(db, async token =>
        {
            var creare = await conturi.CreeazaContAsync(contNou, cerere.Parola);

            if (creare.Cont is not null)
            {
                db.ProfiluriCoordonator.Add(new ProfilCoordonator
                {
                    UtilizatorId = creare.Cont.Id,
                    InstitutieId = cerere.InstitutieId,
                    StatusCerere = StatusCerereCoordonator.IN_ASTEPTARE
                });
                await db.SaveChangesAsync(token);
                return RezultatCerereCoordonator.Trimisa();
            }

            if (!creare.EmailFolosit)
            {
                // datele nu sunt valide: contul nu s-a creat, deci nu e nimic de salvat
                var eroriCont = new Dictionary<string, string[]>();
                if (creare.EroriParola.Count > 0)
                {
                    eroriCont[nameof(CerereCoordonatorRequest.Parola)] = creare.EroriParola.ToArray();
                }
                if (creare.EroriEmail.Count > 0)
                {
                    eroriCont[nameof(CerereCoordonatorRequest.Email)] = creare.EroriEmail.ToArray();
                }
                return RezultatCerereCoordonator.DateInvalide(eroriCont);
            }

            // retrimirea salvează singură, doar când e acceptată; în celelalte cazuri nu e nimic de salvat
            return await RetrimiteAsync(email, cerere, token);
        }, ct);
    }

    // o cerere respinsă se poate trimite din nou, doar cu parola contului existent
    private async Task<RezultatCerereCoordonator> RetrimiteAsync(string email, CerereCoordonatorRequest cerere, CancellationToken ct)
    {
        var cont = await conturi.VerificaCredentialeleAsync(email, cerere.Parola);

        // un cont are un singur rol; mesajul explicit apare doar dacă parola e corectă
        if (cont?.Rol == RolUtilizator.VOLUNTAR)
        {
            return RezultatCerereCoordonator.EmailContVoluntar();
        }

        if (cont is null || cont.Rol != RolUtilizator.COORDONATOR || cont.Status != StatusUtilizator.ACTIV)
        {
            return RezultatCerereCoordonator.EmailFolosit();
        }

        var profil = (await db.ProfiluriCoordonator
                .FromSql($"SELECT * FROM profil_coordonator WHERE utilizator_id = {cont.Id} FOR UPDATE")
                .ToListAsync(ct))
            .SingleOrDefault();

        switch (profil?.StatusCerere)
        {
            case StatusCerereCoordonator.IN_ASTEPTARE:
                return RezultatCerereCoordonator.CerereInAsteptare();

            case StatusCerereCoordonator.RESPINS:
                profil.StatusCerere = StatusCerereCoordonator.IN_ASTEPTARE;
                profil.InstitutieId = cerere.InstitutieId;
                profil.AprobatDeId = null;
                db.Jurnalizeaza(cont.Id, OperatiiAudit.RetrimitereCoordonator, EntitatiAudit.ProfilCoordonator, cont.Id,
                    new { institutieId = cerere.InstitutieId });
                await db.SaveChangesAsync(ct);
                return RezultatCerereCoordonator.Retrimisa();

            default:
                return RezultatCerereCoordonator.EmailFolosit();
        }
    }
}
