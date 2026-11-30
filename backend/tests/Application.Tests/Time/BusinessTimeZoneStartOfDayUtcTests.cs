using Application.Time;

namespace Application.Tests.Time;

public sealed class BusinessTimeZoneStartOfDayUtcTests
{
    private readonly BusinessTimeZone _brasilia = BusinessTimeZone.FromId("America/Sao_Paulo");

    [Fact]
    public void ReturnsMidnightInTheZoneAsUtc()
    {
        var start = _brasilia.StartOfDayUtc(new DateOnly(2026, 11, 1));

        Assert.Equal(new DateTime(2026, 11, 1, 3, 0, 0, DateTimeKind.Utc), start);
        Assert.Equal(DateTimeKind.Utc, start.Kind);
    }

    [Fact]
    public void FollowsTheOffsetOfThatDay()
    {
        // Brasília used daylight saving time (UTC-2) in December 2018.
        var start = _brasilia.StartOfDayUtc(new DateOnly(2018, 12, 1));

        Assert.Equal(new DateTime(2018, 12, 1, 2, 0, 0, DateTimeKind.Utc), start);
    }

    [Fact]
    public void StartsAtTheFirstExistingTimeWhenMidnightWasSkipped()
    {
        // On November 4, 2018 clocks in Brasília jumped from 00:00 to 01:00 (UTC-2), which is 03:00 UTC.
        var start = _brasilia.StartOfDayUtc(new DateOnly(2018, 11, 4));

        Assert.Equal(new DateTime(2018, 11, 4, 3, 0, 0, DateTimeKind.Utc), start);
    }
}
