using GreenLoot.Domain.Enums;

namespace GreenLoot.Domain.Entities;

// Catalogul insignelor (raport, 3.5.6). Codul e cheie naturală: UNIQUE, dar nereferit.
public class Insigna
{
    public int Id { get; set; }
    public string Cod { get; set; } = null!;
    public string Nume { get; set; } = null!;
    public string Descriere { get; set; } = null!;
    public RolUtilizator RolTinta { get; set; } = RolUtilizator.VOLUNTAR;

    // elementul vizual (în raport: elementul din copac; în varianta B îl desenează containerul SGR)
    public string ElementCopac { get; set; } = null!;
    public short Epic { get; set; } = 1;
}

// Codurile folosite de Motorul de Gamificare. „Specialist” are câte o insignă pe material: SPECIALIST_{materialId}.
public static class CoduriInsigne
{
    public const string PrimulPas = "PRIMUL_PAS";
    public const string Explorator = "EXPLORATOR";
    public const string Fidel = "FIDEL";
    public const string Neobosit = "NEOBOSIT";
    public const string Apreciat = "APRECIAT";
    public const string DeIncredere = "DE_INCREDERE";
    public const string ZiuaCurateniei = "ZIUA_CURATENIEI";
    public const string Coechipier = "COECHIPIER";
    public const string OchiDeFotograf = "OCHI_DE_FOTOGRAF";

    public static string Specialist(int materialId) => $"SPECIALIST_{materialId}";
}
