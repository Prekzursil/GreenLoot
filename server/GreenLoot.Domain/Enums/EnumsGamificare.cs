namespace GreenLoot.Domain.Enums;

// moneda unei tranzacții din registrul de puncte (raport, 6.1)
public enum MonedaPuncte
{
    XP,
    FRUNZE
}

// motivul unei tranzacții (raport, 3.5.4); ANULARE e singurul motiv cu valoare negativă (CC-S3)
public enum MotivTranzactie
{
    PARTICIPARE,
    BONUS_PRIMA,
    BONUS_EXPLORATOR,
    BONUS_IMPACT,
    BONUS_RECUNOASTERE,
    BONUS_ECHIPA,
    BONUS_FOTO,
    FEEDBACK,
    ANULARE
}
