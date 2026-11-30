namespace GreenLoot.Domain.Enums;

// Valorile sunt scrise exact ca în raportul de proiectare și se salvează ca text în baza de date.
public enum MotivAnulare { METEO, FORTA_MAJORA, ALTUL }
public enum RolUtilizator
{
    VOLUNTAR,
    COORDONATOR,
    ADMIN,
    SISTEM
}

public enum StatusUtilizator
{
    ACTIV,
    SUSPENDAT,
    STERS
}

public enum StatusCerereCoordonator
{
    IN_ASTEPTARE,
    APROBAT,
    RESPINS
}

public enum StatusActiune
{
    PROPUSA,
    APROBATA,
    RESPINSA,
    ANULATA,
    DESFASURATA,
    VALIDATA,
    NEVALIDATA
}

public enum StatusInscriere
{
    INSCRIS,
    RETRAS,
    PREZENT_NEVALIDAT,
    VALIDAT,
    ABSENT,
    ANULAT
}
