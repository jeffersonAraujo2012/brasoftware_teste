using Application.Time;

namespace Application.Tests.Time;

public sealed class BusinessTimeZoneTodayTests
{
    private readonly BusinessTimeZone _brasilia = BusinessTimeZone.FromId("America/Sao_Paulo");

    [Fact]
    public void RejectsNullClock()
    {
        var exception = Assert.Throws<ArgumentNullException>(() => _brasilia.Today(null!));

        Assert.Equal("clock", exception.ParamName);
    }

    [Fact]
    public void IsStillTheDayBeforeInTheEveningWhenUtcHasTurned()
    {
        // 01:00 UTC on December 1 is 22:00 on November 30 in Brasília.
        var today = _brasilia.Today(new FixedClock(new DateTimeOffset(2026, 12, 1, 1, 0, 0, TimeSpan.Zero)));

        Assert.Equal(new DateOnly(2026, 11, 30), today);
    }

    [Fact]
    public void TurnsAtMidnightInTheZone()
    {
        // 03:00 UTC on December 1 is midnight on December 1 in Brasília.
        var today = _brasilia.Today(new FixedClock(new DateTimeOffset(2026, 12, 1, 3, 0, 0, TimeSpan.Zero)));

        Assert.Equal(new DateOnly(2026, 12, 1), today);
    }

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
