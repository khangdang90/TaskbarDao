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
        Assert.Contains(drives, d => d.Letter == system && d.FreeBytes > 0);
        Assert.All(drives, d => Assert.Matches("^[A-Z]:$", d.Letter));
        Assert.Equal(drives.Count, drives.Select(d => d.Letter).Distinct().Count());
    }
}
