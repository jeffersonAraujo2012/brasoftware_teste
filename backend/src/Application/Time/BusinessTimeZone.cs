namespace Application.Time;

// The time zone of the people who use the system. Creation dates are stored in UTC, but people type and read
// calendar days in their own zone: a filter for November 1 means midnight to midnight in Brasília, not in UTC.
public sealed class BusinessTimeZone
{
    public const string ConfigurationKey = "TimeZone";
    public const string DefaultId = "America/Sao_Paulo";

    private static readonly TimeSpan GapStep = TimeSpan.FromMinutes(30);

    public BusinessTimeZone(TimeZoneInfo zone)
    {
        ArgumentNullException.ThrowIfNull(zone);
        Zone = zone;
    }

    public TimeZoneInfo Zone { get; }

    // IANA ids, such as America/Sao_Paulo, work on Linux and on Windows.
    public static BusinessTimeZone FromId(string? id)
        => new(TimeZoneInfo.FindSystemTimeZoneById(string.IsNullOrWhiteSpace(id) ? DefaultId : id));

    public DateOnly Today(TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        var now = TimeZoneInfo.ConvertTimeFromUtc(clock.GetUtcNow().UtcDateTime, Zone);
        return DateOnly.FromDateTime(now);
    }

    // The UTC instant at which the day starts in this zone.
    public DateTime StartOfDayUtc(DateOnly day)
    {
        var start = day.ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified);
        // Where daylight saving time began at midnight, the day started at the first time that existed,
        // such as 01:00 on November 4, 2018 in Brasília.
        while (Zone.IsInvalidTime(start))
        {
            start = start.Add(GapStep);
        }

        return TimeZoneInfo.ConvertTimeToUtc(start, Zone);
    }
}
