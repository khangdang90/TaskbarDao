using System.IO;
using Microsoft.Win32;
using TaskbarDao.Services;
using Xunit;

namespace TaskbarDao.Tests;

public sealed class UninstallerTests : IDisposable
{
    readonly string _base = Path.Combine(Path.GetTempPath(), "TaskbarDaoTest-" + Guid.NewGuid().ToString("N"));
    string Data => Path.Combine(_base, "Roaming");
    string Docs => Path.Combine(_base, "Docs");
    string Profile => Path.Combine(_base, "User");

    public UninstallerTests() { foreach (var d in new[] { Data, Docs, Profile }) Directory.CreateDirectory(d); }
    public void Dispose() => Directory.Delete(_base, true);

    string Make(params string[] parts) => Directory.CreateDirectory(Path.Combine([_base, .. parts])).FullName;

    static InstalledApp App(string name, string publisher = "", string? folder = null, string? icon = null, string command = "x.exe") =>
        new(name, publisher, "", command, folder, icon, RegistryHive.CurrentUser, RegistryView.Default, name);

    List<Leftover> Find(InstalledApp app, params InstalledApp[] others) => Uninstaller.FindLeftovers(app, [.. others], [Data], [Docs], Profile);

    [Theory]
    [InlineData("WinRAR 7.30 (x64)", "WinRAR")]
    [InlineData("UltraViewer phiên bản 6.6.133", "UltraViewer")]
    [InlineData("Ollama version 0.40.26", "Ollama")]
    [InlineData("Microsoft Visual Studio Code (User)", "Microsoft Visual Studio Code")]
    [InlineData("Dota 2", "Dota 2")]
    public void CleanName_BoPhienBan(string name, string expected) => Assert.Equal(expected, Uninstaller.CleanName(name));

    [Fact]
    public void Key_BoDauTiengViet() => Assert.Equal(Uninstaller.Key("CocCoc"), Uninstaller.Key("Cốc Cốc"));

    [Theory]
    [InlineData("\"C:\\A B\\u.exe\" --uninstall -x", "C:\\A B\\u.exe", "--uninstall -x")]
    [InlineData("MsiExec.exe /I{123}", "MsiExec.exe", "/I{123}")]
    public void Split_TachFileVaThamSo(string command, string file, string arguments) => Assert.Equal((file, arguments), Uninstaller.Split(command));

    [Fact]
    public void Split_DuongDanCoDauCachKhongNgoacKep()
    {
        var exe = Path.Combine(Make("My App"), "uninst.exe");
        File.WriteAllText(exe, "");
        Assert.Equal((exe, "/S"), Uninstaller.Split(exe + " /S"));
    }

    [Fact]
    public void Leftovers_LayDungThuMucVaGhiLyDo()
    {
        var name = Make("Roaming", "Zalo");
        var similar = Make("Roaming", "ZaloPC");
        var dot = Make("User", ".zalo");
        var doc = Make("Docs", "Zalo");
        Make("Roaming", "Other");
        Make("User", "Zalo"); // không có dấu chấm: không xét
        var found = Find(App("Zalo 26.12.20", "VNG Corp."));
        Assert.Equal(new[] { new Leftover(name, Reason.SameName, false), new(dot, Reason.SameName, false), new(similar, Reason.SimilarName, false), new(doc, Reason.SameName, true) }, found);
    }

    [Fact]
    public void Leftovers_ChiLayThuMucConCuaHang()
    {
        var chrome = Make("Roaming", "Google", "Chrome");
        Make("Roaming", "Google", "Drive");
        Assert.Equal([new Leftover(chrome, Reason.PublisherAndName, false)], Find(App("Google Chrome", "Google LLC")));
    }

    [Fact]
    public void Leftovers_BoQuaThuMucAppKhacDangDung()
    {
        Make("Roaming", "Python", "3.14");
        Make("Roaming", "Git");
        // App khác cài bên trong, và app khác trùng tên.
        Assert.Empty(Find(App("Python 3.15.2"), App("Something", folder: Path.Combine(Data, "Python", "3.14"))));
        Assert.Empty(Find(App("Git"), App("Git 2.0")));
    }

    [Fact]
    public void Leftovers_TenCuaAppKhacKhopHonThiBoQua()
    {
        Make("Roaming", "ZoomNotesData");
        Assert.Empty(Find(App("Zoom"), App("Zoom Notes")));
    }

    [Fact]
    public void Leftovers_TenNamTrongTenAppKhacThiKhongChac()
    {
        var dir = Make("User", ".copilot");
        Assert.Equal([new Leftover(dir, Reason.SimilarName, false)], Find(App("Copilot"), App("GitHub Copilot CLI")));
    }

    [Fact]
    public void Leftovers_KhongDungThuMucDungChung()
    {
        Make("Roaming", "Microsoft");
        Make("Roaming", "Update");
        Assert.Empty(Find(App("Microsoft", "Microsoft Corporation", icon: @"C:\x\Update.exe")));
        Assert.Empty(Find(App("Web", command: "chrome.exe --uninstall-app-id=abc")));
    }

    [Fact]
    public void Leftovers_BoQuaThuMucLienKet()
    {
        var target = Make("Elsewhere");
        using (var p = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("cmd.exe", $"/c mklink /J \"{Path.Combine(Data, "Zalo")}\" \"{target}\"") { CreateNoWindow = true })!) p.WaitForExit();
        Assert.True(Directory.Exists(Path.Combine(Data, "Zalo")));
        Assert.Empty(Find(App("Zalo")));
        Directory.Delete(Path.Combine(Data, "Zalo"));
    }

    [Fact]
    public void IsOwnFolder_ChanThuMucNguyHiem()
    {
        string S(Environment.SpecialFolder f) => Environment.GetFolderPath(f);
        foreach (var bad in new[] { "", "abc", @"C:\", @"\\server\share\App", S(Environment.SpecialFolder.Windows), S(Environment.SpecialFolder.System), S(Environment.SpecialFolder.ProgramFiles),
            S(Environment.SpecialFolder.ProgramFiles) + @"\", S(Environment.SpecialFolder.UserProfile), S(Environment.SpecialFolder.ApplicationData), S(Environment.SpecialFolder.MyDocuments),
            S(Environment.SpecialFolder.CommonProgramFiles), Path.Combine(S(Environment.SpecialFolder.ProgramFilesX86), "Intel") })
            Assert.False(Uninstaller.IsOwnFolder(bad), bad);
        Assert.True(Uninstaller.IsOwnFolder(Path.Combine(S(Environment.SpecialFolder.ProgramFiles), "WinRAR")));
    }

    [Fact]
    public void Find_ChonAppTheoThuMucVaMaWebApp()
    {
        var chrome = App("Chrome", folder: @"C:\P\Chrome");
        var inner = App("Inner", folder: @"C:\P\Chrome\Inner");
        var web = App("Web", folder: @"C:\P\Chrome", command: "chrome.exe --uninstall-app-id=abcdef");
        List<InstalledApp> apps = [web, chrome, inner];
        Assert.Equal(chrome, Uninstaller.Find(apps, @"C:\P\Chrome\chrome.exe"));
        Assert.Equal(inner, Uninstaller.Find(apps, @"C:\P\Chrome\Inner\a.exe"));
        Assert.Equal(web, Uninstaller.Find(apps, @"shell:AppsFolder\Chrome._crx_abcdef"));
        Assert.Null(Uninstaller.Find(apps, @"C:\P\ChromeX\a.exe"));
        Assert.Equal(web, Uninstaller.Find(apps, @"shell:AppsFolder\Chrome._crx_abef")); // mã bị bỏ đoạn giữa
        Assert.Null(Uninstaller.Find(apps, @"shell:AppsFolder\Chrome._crx_abxf"));
    }

    [Fact]
    public void GetApps_DocDuocDanhSachCuaWindows()
    {
        var apps = Uninstaller.GetApps();
        Assert.NotEmpty(apps);
        Assert.All(apps, a => Assert.True(Uninstaller.IsInstalled(a)));
        Assert.All(apps, a => Assert.True(a.Folder == null || Uninstaller.IsOwnFolder(a.Folder)));
    }
}
