using GreenLoot.Domain.Enums;

namespace GreenLoot.Application.Auth;

public interface IConturiService
{
   
    Task<ContUtilizator?> VerificaCredentialeleAsync(string email, string parola);

    
    Task<RezultatCreareCont> CreeazaContAsync(ContNou date, string parola);

    // contul tehnic SISTEM, autorul operațiilor automate din jurnalul de audit
    Task<Guid> IdContSistemAsync(CancellationToken ct = default);

    // adminii activi, pentru notificarea acțiunilor nevalidate în 7 zile (raport, E11)
    Task<IReadOnlyList<Guid>> IduriAdminiActiviAsync(CancellationToken ct = default);

    Task<IReadOnlyDictionary<Guid, DateCont>> DateConturiAsync(IReadOnlyCollection<Guid> iduri, CancellationToken ct = default);

    // pagina Contul meu
    Task<ProfilCont?> ProfilContAsync(Guid id, CancellationToken ct = default);

    Task<RezultatModificareCont> ModificaDateleAsync(Guid id, string nume, string prenume, int orasId);

    Task<RezultatModificareCont> SchimbaParolaAsync(Guid id, string parolaCurenta, string parolaNoua);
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

public record ProfilCont(
    Guid Id,
    string Email,
    string Nume,
    string Prenume,
    RolUtilizator Rol,
    StatusUtilizator Status,
    int OrasId,
    DateTime? ConsimtamantLa,
    DateTime CreatLa);

public enum EroareModificareCont
{
    ContInexistent,
    ParolaCurentaGresita,
    ParolaInvalida,
    Conflict,
    Altele
}

public record RezultatModificareCont(EroareModificareCont? Eroare, IReadOnlyList<string> Mesaje)
{
    public bool Reusit => Eroare is null;
}
