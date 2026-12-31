using TaskbarDao.Services;
using Xunit;

namespace TaskbarDao.Tests;

public class TimeZoneLabelTests
{
    [Theory]
    [InlineData(420, "UTC+7")]
    [InlineData(0, "UTC+0")]
    [InlineData(-30, "UTC-0:30")]
    [InlineData(-210, "UTC-3:30")]
    [InlineData(345, "UTC+5:45")]
    [InlineData(840, "UTC+14")]
    [InlineData(-720, "UTC-12")]
    public void Format(int minutes, string expected) => Assert.Equal(expected, TimeZoneLabel.Format(TimeSpan.FromMinutes(minutes)));
}
