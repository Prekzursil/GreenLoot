namespace GreenLoot.Application.Common;

public static class ExtensiiData
{
    public static DateTime LaUtc(this DateTime data) =>
        DateTime.SpecifyKind(data, DateTimeKind.Utc);
}