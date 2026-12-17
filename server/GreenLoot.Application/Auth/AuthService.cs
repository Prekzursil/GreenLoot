using GreenLoot.Application.Common;
using GreenLoot.Domain.Audit;
using GreenLoot.Domain.Entities;
using GreenLoot.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace GreenLoot.Application.Auth;


public class AuthService : IAuthService
{
    private readonly IGreenLootDbContext _db;
    private readonly IConturiService _conturi;
    private readonly IJwtTokenService _tokenuri;

    public AuthService(IGreenLootDbContext db, IConturiService conturi, IJwtTokenService tokenuri)
    {
        _db = db;
        _conturi = conturi;
        _tokenuri = tokenuri;
    }

    public async Task<RezultatAuth> InregistreazaAsync(InregistrareRequest cerere, CancellationToken ct = default)
    {
        
        var erori = new Dictionary<string, string[]>();

        if (!cerere.ConsimtamantGdpr)
        {
            erori[nameof(InregistrareRequest.ConsimtamantGdpr)] = ["Consimțământul GDPR este obligatoriu."];
        }

        if (!await _db.Orase.AnyAsync(o => o.Id == cerere.OrasId, ct))
        {
            erori[nameof(InregistrareRequest.OrasId)] = ["Orașul ales nu există."];
        }

        if (erori.Count > 0)
        {
            return RezultatAuth.DateInvalide(erori);
        }

        
        var contNou = new ContNou(
            Email: cerere.Email.Trim(),
            Nume: cerere.Nume.Trim(),
            Prenume: cerere.Prenume.Trim(),
            Rol: RolUtilizator.VOLUNTAR,
            OrasId: cerere.OrasId,
            ConsimtamantLa: DateTime.UtcNow);

        // contul și profilul de voluntar se salvează în aceeași tranzacție: fără profil nu se poate face înscrierea
        // Cu EnableRetryOnFailure, o tranzacție proprie trebuie rulată prin strategia de reîncercare (ca în DateDemo)
        var strategie = _db.Database.CreateExecutionStrategy();
        return await strategie.ExecuteAsync(async () =>
        {
            await using var tranzactie = await _db.Database.BeginTransactionAsync(ct);

            var creare = await _conturi.CreeazaContAsync(contNou, cerere.Parola);

            if (creare.EmailFolosit)
            {
                return RezultatAuth.EmailFolosit();
            }

            if (creare.Cont is null)
            {
                var eroriCont = new Dictionary<string, string[]>();
                if (creare.EroriParola.Count > 0)
                {
                    eroriCont[nameof(InregistrareRequest.Parola)] = creare.EroriParola.ToArray();
                }
                if (creare.EroriEmail.Count > 0)
                {
                    eroriCont[nameof(InregistrareRequest.Email)] = creare.EroriEmail.ToArray();
                }
                return RezultatAuth.DateInvalide(eroriCont);
            }

            // Rol = VOLUNTAR implicit; cheia compusă (utilizator_id, rol) leagă profilul de cont
            _db.ProfiluriVoluntar.Add(new ProfilVoluntar { UtilizatorId = creare.Cont.Id });
            await _db.SaveChangesAsync(ct);

            await tranzactie.CommitAsync(ct);

            return RezultatAuth.Reusit(CreeazaRaspuns(creare.Cont));
        });
    }

    public async Task<RezultatAuth> AutentificaAsync(AutentificareRequest cerere)
    {
        var cont = await _conturi.VerificaCredentialeleAsync(cerere.Email.Trim(), cerere.Parola);

        // SISTEM este contul tehnic (nu are parolă); un cont STERS se tratează ca inexistent
        if (cont is null || cont.Rol == RolUtilizator.SISTEM || cont.Status == StatusUtilizator.STERS)
        {
            return RezultatAuth.CredentialeInvalide();
        }

        if (cont.Status == StatusUtilizator.SUSPENDAT)
        {
            return RezultatAuth.ContSuspendat();
        }

        if (cont.Rol == RolUtilizator.COORDONATOR)
        {
            var statusCerere = await _db.ProfiluriCoordonator
                .Where(p => p.UtilizatorId == cont.Id)
                .Select(p => (StatusCerereCoordonator?)p.StatusCerere)
                .FirstOrDefaultAsync();

            if (statusCerere == StatusCerereCoordonator.RESPINS)
            {
                var id = cont.Id.ToString();
                var motive = await _db.UltimeleMotiveAsync(OperatiiAudit.RespingereCoordonator, [id]);
                return RezultatAuth.CerereRespinsa(motive.GetValueOrDefault(id));
            }

            if (statusCerere != StatusCerereCoordonator.APROBAT)
            {
                return RezultatAuth.CerereInAsteptare();
            }
        }

        return RezultatAuth.Reusit(CreeazaRaspuns(cont));
    }

    private AutentificareResponse CreeazaRaspuns(ContUtilizator cont)
    {
        var token = _tokenuri.Genereaza(cont);

        return new AutentificareResponse
        {
            Token = token.Token,
            ExpiraLa = token.ExpiraLa,
            TrebuieSchimbataParola = StampaCont.CereSchimbareaParolei(cont.Stampa),
            Utilizator = new UtilizatorAutentificat
            {
                Id = cont.Id,
                Email = cont.Email,
                Nume = cont.Nume,
                Prenume = cont.Prenume,
                Rol = cont.Rol.ToString()
            }
        };
    }
}
