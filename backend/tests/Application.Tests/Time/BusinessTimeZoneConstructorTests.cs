using Application.Time;

namespace Application.Tests.Time;

public sealed class BusinessTimeZoneConstructorTests
{
    [Fact]
    public void RejectsNullZone()
    {
        var exception = Assert.Throws<ArgumentNullException>(() => new BusinessTimeZone(null!));

        Assert.Equal("zone", exception.ParamName);
    }

    [Fact]
    public void KeepsTheZone()
    {
        var timeZone = new BusinessTimeZone(TimeZoneInfo.Utc);

        Assert.Same(TimeZoneInfo.Utc, timeZone.Zone);
    }
}
