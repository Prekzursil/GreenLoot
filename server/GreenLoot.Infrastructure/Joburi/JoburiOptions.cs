namespace GreenLoot.Infrastructure.Joburi;

// Setările din secțiunea 'Joburi' a configurării (appsettings.json)
public class JoburiOptions
{
    public const string Sectiune = "Joburi";

    public int IntervalMinute { get; set; } = 5;
}
