using System.IO;
using TaskbarDao.Services;
using Xunit;

namespace TaskbarDao.Tests;

public class DrivesTests
{
    [Fact]
    public void Get_CoOWindows_VaDungDang()
    {
        var drives = Drives.Get();
        var system = Path.GetPathRoot(Environment.SystemDirectory)!.TrimEnd('\\');
        Assert.Contains(drives, d => d.Letter == system && d.FreeBytes > 0 && d.UsedPercent is > 0 and <= 100);
        Assert.All(drives, d => Assert.Matches("^[A-Z]:$", d.Letter));
        Assert.Equal(drives.Count, drives.Select(d => d.Letter).Distinct().Count());
    }

    [Fact]
    public void Get_OWindowsKhongPhaiOCamRoi() =>
        Assert.False(Drives.Get().Single(d => d.Letter == Path.GetPathRoot(Environment.SystemDirectory)!.TrimEnd('\\')).Removable);

    [Theory]
    [InlineData(1000, 250, 75)]
    [InlineData(1000, 1000, 0)]
    [InlineData(1000, 0, 100)]
    [InlineData(0, 0, null)]
    public void Percent_LaPhanDaDung(long total, long free, int? expected) => Assert.Equal(expected, Drives.Percent(total, free));
}
