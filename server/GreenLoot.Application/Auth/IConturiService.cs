using GreenLoot.Domain.Enums;

namespace GreenLoot.Application.Auth;

public interface IConturiService
{
    // contul, dacă emailul există și parola este corectă; altfel null
    Task<ContUtilizator?> VerificaCredentialeleAsync(string email, string parola);

    // creează contul (parola se salvează ca hash); nu deschide tranzacții proprii
    Task<RezultatCreareCont> CreeazaContAsync(ContNou date, string parola);
}

// Date cont fără detaliile Identity
public record ContUtilizator(
    Guid Id,
    string Email,
    string Nume,
    string Prenume,
    RolUtilizator Rol,
    StatusUtilizator Status);

public record ContNou(
    string Email,
    string Nume,
    string Prenume,
    RolUtilizator Rol,
    int OrasId,
    DateTime ConsimtamantLa);

// Cont != null înseamnă reușită
public record RezultatCreareCont(
    ContUtilizator? Cont,
    bool EmailFolosit,
    IReadOnlyList<string> EroriParola,
    IReadOnlyList<string> EroriEmail);
