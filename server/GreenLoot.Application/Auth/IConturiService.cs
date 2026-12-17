using GreenLoot.Domain.Enums;

namespace GreenLoot.Application.Auth;

public interface IConturiService
{
   
    Task<ContUtilizator?> VerificaCredentialeleAsync(string email, string parola);

    
    Task<RezultatCreareCont> CreeazaContAsync(ContNou date, string parola);

    // contul tehnic SISTEM, autorul operațiilor automate din jurnalul de audit
    Task<Guid> IdContSistemAsync(CancellationToken ct = default);

    Task<IReadOnlyDictionary<Guid, DateCont>> DateConturiAsync(IReadOnlyCollection<Guid> iduri, CancellationToken ct = default);

    // pagina Contul meu
    Task<ProfilCont?> ProfilContAsync(Guid id, CancellationToken ct = default);

    Task<RezultatModificareCont> ModificaDateleAsync(Guid id, string nume, string prenume, int orasId);

    Task<RezultatModificareCont> SchimbaParolaAsync(Guid id, string parolaCurenta, string parolaNoua);

    // administrarea conturilor de către administrator (AdminConturiService). Scrierile trec prin Identity, pe
    // același DbContext ca al cererii, deci intră în tranzacția deschisă de serviciu, împreună cu jurnalul
    Task<PaginaConturi> CautaAsync(FiltruConturi filtru, CancellationToken ct = default);

    // contul cu rândul lui blocat până la commit (SELECT ... FOR UPDATE), pentru verificarea precondițiilor
    Task<ContAdmin?> BlocheazaContAsync(Guid id, CancellationToken ct = default);

    Task<bool> ExistaEmailAsync(string email, CancellationToken ct = default);

    // fiecare scriere își verifică iar precondiția pe rândul blocat și răspunde cu conflict (vezi EroareModificareCont)
    // dacă starea contului s-a schimbat între verificarea din serviciu și scriere
    Task<RezultatModificareCont> SuspendaAsync(Guid id);
    Task<RezultatModificareCont> ReactivazaAsync(Guid id);
    Task<RezultatModificareCont> DeblocheazaAsync(Guid id);

    // parolă dată de administrator, fără cea curentă; șterge și blocarea contului
    Task<RezultatModificareCont> SeteazaParolaAsync(Guid id, string parola);

    Task<RezultatCreareCont> CreeazaAdministratorAsync(
        string nume, string prenume, string email, int orasId, string parola);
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

// un cont așa cum îl vede administratorul. BlocatPanaLa e termenul din coloană, chiar dacă a și trecut
// (null doar când contul nu a fost niciodată blocat): dacă mai e în vigoare hotărăște ReguliAdminConturi
public record ContAdmin(
    Guid Id,
    string Email,
    string Nume,
    string Prenume,
    RolUtilizator Rol,
    StatusUtilizator Status,
    DateTime CreatLa,
    DateTimeOffset? BlocatPanaLa,
    bool AreParola);

// ce anume cere administratorul de la lista de conturi: textul de căutat (curățat), pagina și filtrele
public record FiltruConturi(
    string? Cautare,
    int Pag,
    int PePagina,
    RolUtilizator? Rol,
    StatusUtilizator? Status);

public record PaginaConturi(IReadOnlyList<ContAdmin> Elemente, int Total);
