using System.IO;
using TaskbarDao.Services;
using Xunit;

namespace TaskbarDao.Tests;

public sealed class DailyTrafficTests : IDisposable
{
    static readonly DateOnly Day1 = new(2026, 12, 31), Day2 = new(2027, 1, 1);
    readonly string _path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".json");
    public void Dispose() => File.Delete(_path);

    [Fact]
    public void Same_day_continues_after_restart()
    {
        var a = new DailyTraffic(_path, Day1);
        a.Add(100, Day1); a.Add(50, Day1); a.Save();
        Assert.Equal(150, new DailyTraffic(_path, Day1).Bytes);
    }

    [Fact]
    public void New_day_resets_while_running_and_after_restart()
    {
        var a = new DailyTraffic(_path, Day1);
        a.Add(100, Day1); a.Save();
        Assert.Equal(0, new DailyTraffic(_path, Day2).Bytes);
        a.Add(7, Day2);
        Assert.Equal(7, a.Bytes);
    }

    [Fact]
    public void Broken_file_starts_from_zero()
    {
        File.WriteAllText(_path, "{hỏng");
        Assert.Equal(0, new DailyTraffic(_path, Day1).Bytes);
    }

    [Fact]
    public void Locked_file_is_skipped_and_saved_next_time()
    {
        var a = new DailyTraffic(_path, Day1);
        a.Add(100, Day1); a.Save();
        a.Add(50, Day1);
        using (new FileStream(_path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite)) a.Save(); // app khác đang giữ file
        Assert.Equal(100, new DailyTraffic(_path, Day1).Bytes);
        a.Save();
        Assert.Equal(150, new DailyTraffic(_path, Day1).Bytes);
    }

    [Theory]
    [InlineData(0, "0 MB")]
    [InlineData(5242880, "5 MB")]
    [InlineData(1610612736, "1.50 GB")]
    public void Format(long bytes, string expected) => Assert.Equal(expected, DailyTraffic.Format(bytes));
}
