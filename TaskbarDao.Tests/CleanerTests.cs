using System.IO;
using TaskbarDao.Services;
using Xunit;

namespace TaskbarDao.Tests;

public sealed class CleanerTests : IDisposable
{
    readonly string _base = Path.Combine(Path.GetTempPath(), "TaskbarDaoTest-" + Guid.NewGuid().ToString("N"));
    string Root => Path.Combine(_base, "Temp");
    string Outside => Path.Combine(_base, "Outside");

    public CleanerTests() { Directory.CreateDirectory(Root); Directory.CreateDirectory(Outside); }
    public void Dispose() => Directory.Delete(_base, true);

    static string Make(string path, int hoursOld)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, "12345");
        var t = DateTime.UtcNow.AddHours(-hoursOld);
        File.SetCreationTimeUtc(path, t);
        File.SetLastWriteTimeUtc(path, t);
        return path;
    }

    (long Freed, int Skipped) Clean() => Cleaner.Delete(Cleaner.Scan(Root, "*", DateTime.UtcNow), Root);

    [Fact]
    public void Deletes_old_files_and_emptied_folders_but_keeps_root_and_recent()
    {
        var old = Make(Path.Combine(Root, "a", "b", "old.tmp"), 48);
        var recent = Make(Path.Combine(Root, "c", "new.tmp"), 1);
        Assert.Equal((5L, 0), Clean());
        Assert.False(File.Exists(old));
        Assert.False(Directory.Exists(Path.Combine(Root, "a")));
        Assert.True(File.Exists(recent));
        Assert.True(Directory.Exists(Root));
    }

    [Fact]
    public void Emptying_everything_still_keeps_root()
    {
        Make(Path.Combine(Root, "old.tmp"), 48);
        Clean();
        Assert.True(Directory.Exists(Root));
    }

    [Fact]
    public void Skips_excluded_folder_only()
    {
        Make(Path.Combine(Root, ".net", "App", "lib.dll"), 48);
        var similar = Make(Path.Combine(Root, ".network", "old.tmp"), 48);
        var found = Cleaner.Scan(Root, "*", DateTime.UtcNow, Path.Combine(Root, ".net"));
        Assert.Equal(similar, Assert.Single(found).FullName);
    }

    [Fact]
    public void Skips_file_in_use()
    {
        var path = Make(Path.Combine(Root, "busy.tmp"), 48);
        using var busy = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        Assert.Equal((0L, 1), Clean());
        Assert.True(File.Exists(path));
    }

    [Fact]
    public void Never_follows_junction_outside()
    {
        var precious = Make(Path.Combine(Outside, "precious.txt"), 48);
        var link = Path.Combine(Root, "link");
        using (var p = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("cmd.exe", $"/c mklink /J \"{link}\" \"{Outside}\"") { CreateNoWindow = true })!)
            p.WaitForExit();
        Assert.True(Directory.Exists(link)); // junction đã tạo được thật
        Clean();
        Assert.True(File.Exists(precious));
        Directory.Delete(link);
    }
}
