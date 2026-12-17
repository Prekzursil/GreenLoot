namespace GreenLoot.Application.Common;

// Fusul orar al orelor trimise fără offset: clientul trimite ora locală din România, iar serverul
// compară și salvează momente în UTC. Zona se poate schimba din setarea App:FusOrar (id IANA);
// dacă serviciul nu primește un FusOrar, se folosește cel prestabilit.
public sealed class FusOrar
{
    public const string SectiuneConfigurare = "App:FusOrar";
    public const string IdImplicit = "Europe/Bucharest";

    private readonly TimeZoneInfo zona;

    public static FusOrar Prestabilit { get; } = new();

    public FusOrar(string? id = null)
    {
        Id = string.IsNullOrWhiteSpace(id) ? IdImplicit : id;
        zona = TimeZoneInfo.FindSystemTimeZoneById(Id);
    }

    public string Id { get; }

    // Ora fără offset (Kind = Unspecified) se citește în acest fus orar; una cu offset sau în UTC
    // e deja un moment și se păstrează. Rezultatul are mereu Kind = Utc.
    public DateTime InUtc(DateTime data) => data.Kind switch
    {
        DateTimeKind.Utc => data,
        DateTimeKind.Local => data.ToUniversalTime(),
        _ => DinOraLocalaInUtc(data)
    };

    // invers: momentul în UTC devine ora din acest fus, pentru afișat (dată, oră)
    public DateTime InLocal(DateTime utc) =>
        TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), zona);

    // o zi de calendar din acest fus, ca interval [început, sfârșit) în UTC (filtrul după dată)
    public (DateTime DeLa, DateTime PanaLa) ZiuaInUtc(DateOnly zi) =>
        (DinOraLocalaInUtc(zi.ToDateTime(TimeOnly.MinValue)),
         DinOraLocalaInUtc(zi.AddDays(1).ToDateTime(TimeOnly.MinValue)));

    private DateTime DinOraLocalaInUtc(DateTime oraLocala)
    {
        var data = DateTime.SpecifyKind(oraLocala, DateTimeKind.Unspecified);

        // la trecerea la ora de vară, ora sărită (ex. 03:30 în noaptea de 30 spre 31 martie) nu există:
        // se citește ca și cum ceasul n-ar fi fost dat înainte, adică cu lungimea intervalului sărit mai devreme
        if (zona.IsInvalidTime(data))
        {
            var inceput = data;
            while (inceput > data.AddHours(-3) && zona.IsInvalidTime(inceput.AddMinutes(-1)))
            {
                inceput = inceput.AddMinutes(-1);
            }

            var sfarsit = data;
            while (sfarsit < data.AddHours(3) && zona.IsInvalidTime(sfarsit))
            {
                sfarsit = sfarsit.AddMinutes(1);
            }

            data -= sfarsit - inceput;
        }

        return TimeZoneInfo.ConvertTimeToUtc(data, zona);
    }
}
