using GreenLoot.Domain.Enums;

namespace GreenLoot.Application.Auth;

public interface IConturiService
{
   
    Task<ContUtilizator?> VerificaCredentialeleAsync(string email, string parola);

    
    Task<RezultatCreareCont> CreeazaContAsync(ContNou date, string parola);

    // contul tehnic SISTEM, autorul operațiilor automate din jurnalul de audit
    Task<Guid> IdContSistemAsync(CancellationToken ct = default);

    Task<IReadOnlyDictionary<Guid, DateCont>> DateConturiAsync(IReadOnlyCollection<Guid> iduri, CancellationToken ct = default);
}


public record ContUtilizator(
    Guid Id,
    string Email,
    string Nume,
    string Prenume,
    RolUtilizator Rol,
    StatusUtilizator Status);

public record DateCont(
    Guid Id,
    string Email,
    string Nume,
    string Prenume,
    int OrasId,
    StatusUtilizator Status,
    DateTime CreatLa);

public record ContNou(
    string Email,
    string Nume,
    string Prenume,
    RolUtilizator Rol,
    int OrasId,
    DateTime ConsimtamantLa);


public record RezultatCreareCont(
    ContUtilizator? Cont,
    bool EmailFolosit,
    IReadOnlyList<string> EroriParola,
    IReadOnlyList<string> EroriEmail);
