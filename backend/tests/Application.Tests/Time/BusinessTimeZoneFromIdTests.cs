using Application.Time;

namespace Application.Tests.Time;

public sealed class BusinessTimeZoneFromIdTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void UsesBrasiliaWhenNoIdIsConfigured(string? id)
    {
        var timeZone = BusinessTimeZone.FromId(id);

        Assert.Equal(TimeZoneInfo.FindSystemTimeZoneById(BusinessTimeZone.DefaultId).Id, timeZone.Zone.Id);
    }

    [Fact]
    public void UsesTheConfiguredId()
    {
        var timeZone = BusinessTimeZone.FromId("Europe/Lisbon");

        Assert.Equal(TimeZoneInfo.FindSystemTimeZoneById("Europe/Lisbon").Id, timeZone.Zone.Id);
    }

    [Fact]
    public void RejectsAnUnknownId()
    {
        Assert.Throws<TimeZoneNotFoundException>(() => BusinessTimeZone.FromId("Mars/Olympus_Mons"));
    }
}
