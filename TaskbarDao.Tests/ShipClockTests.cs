using TaskbarDao.Services;
using Xunit;

namespace TaskbarDao.Tests;

public class ShipClockTests
{
    static readonly DateTime Utc = new(2026, 12, 31, 20, 15, 0, DateTimeKind.Utc);

    [Fact]
    public void East_crosses_into_next_day() =>
        Assert.Equal(new DateTime(2027, 1, 1, 3, 15, 0), ShipClock.ShipTime(Utc, 420));

    [Fact]
    public void Extremes()
    {
        Assert.Equal(new DateTime(2026, 12, 31, 8, 15, 0), ShipClock.ShipTime(Utc, -720));
        Assert.Equal(new DateTime(2027, 1, 1, 10, 15, 0), ShipClock.ShipTime(Utc, 840));
    }

    [Fact]
    public void Half_hour() =>
        Assert.Equal(new DateTime(2027, 1, 1, 1, 45, 0), ShipClock.ShipTime(Utc, 330));

    [Theory]
    [InlineData(420, "UTC+7")]
    [InlineData(0, "UTC+0")]
    [InlineData(-210, "UTC-3:30")]
    [InlineData(-30, "UTC-0:30")]
    [InlineData(330, "UTC+5:30")]
    [InlineData(9999, "UTC+14")]
    [InlineData(-9999, "UTC-12")]
    public void Label(int minutes, string expected) => Assert.Equal(expected, ShipClock.OffsetLabel(minutes));
}
