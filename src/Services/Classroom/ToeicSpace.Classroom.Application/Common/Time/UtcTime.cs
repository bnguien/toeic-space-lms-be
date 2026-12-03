namespace ToeicSpace.Classroom.Application.Common.Time;

public static class UtcTime
{
    /// <summary>Client timestamps without an offset are taken as UTC; local ones are converted.</summary>
    public static DateTime Normalize(DateTime value) => value.Kind switch
    {
        DateTimeKind.Utc => value,
        DateTimeKind.Local => value.ToUniversalTime(),
        _ => DateTime.SpecifyKind(value, DateTimeKind.Utc)
    };

    public static DateTime? Normalize(DateTime? value) => value is { } v ? Normalize(v) : null;
}
