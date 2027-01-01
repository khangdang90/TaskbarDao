using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace TaskbarDao.Services;

/// <summary>Một app trong danh sách gỡ cài đặt của Windows. Folder là thư mục cài, null nếu app không khai.</summary>
public sealed record InstalledApp(string Name, string Publisher, string Version, string UninstallCommand,
    string? Folder, string? IconPath, RegistryHive Hive, RegistryView View, string KeyPath)
{
    /// <summary>Web app của Chrome, Edge, Cốc Cốc: dữ liệu nằm chung trong trình duyệt, không có thư mục riêng.</summary>
    public bool IsWebApp => UninstallCommand.Contains("--uninstall-app-id=");
}

/// <summary>Vì sao nghi thư mục là của app vừa gỡ, xếp từ chắc nhất tới kém chắc nhất.</summary>
public enum Reason { InstallFolder, PublisherAndName, SameName, SameExeName, SimilarName }

/// <summary>Một thư mục còn sót. Personal là thư mục chứa file người dùng tự tạo: chỉ hiện, không cho xóa.</summary>
public sealed record Leftover(string Path, Reason Reason, bool Personal);

/// <summary>Gỡ app bằng trình gỡ của chính nó, rồi tìm thư mục dữ liệu còn sót.</summary>
public static class Uninstaller
{
    // ---------- Danh sách app ----------

    public static List<InstalledApp> GetApps()
    {
        const string path = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall";
        var apps = new List<InstalledApp>();
        foreach (var (hive, view) in new[] { (RegistryHive.LocalMachine, RegistryView.Registry64), (RegistryHive.LocalMachine, RegistryView.Registry32), (RegistryHive.CurrentUser, RegistryView.Default) })
        {
            using var root = RegistryKey.OpenBaseKey(hive, view);
            using var list = root.OpenSubKey(path);
            foreach (var id in list?.GetSubKeyNames() ?? [])
            {
                using var k = list!.OpenSubKey(id);
                string Text(string name) => (k?.GetValue(name) as string ?? "").Trim();
                // Giống Settings của Windows: bỏ thành phần hệ thống và bản vá.
                if (Text("DisplayName") is not { Length: > 0 } title || Text("UninstallString") is not { Length: > 0 } command
                    || k!.GetValue("SystemComponent") is 1 || Text("ParentKeyName").Length > 0) continue;
                var icon = Regex.Replace(Text("DisplayIcon"), @",-?\d+$", "").Trim('"');
                apps.Add(new(title, Text("Publisher"), Text("DisplayVersion"), command,
                    FindFolder(Text("InstallLocation"), icon, command), icon.Length > 0 ? icon : null, hive, view, path + @"\" + id));
            }
        }
        return apps.OrderBy(a => a.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    public static bool IsInstalled(InstalledApp app)
    {
        using var root = RegistryKey.OpenBaseKey(app.Hive, app.View);
        using var k = root.OpenSubKey(app.KeyPath);
        return k != null;
    }

    static string? FindFolder(string location, string icon, string command)
    {
        var uninstaller = command.Contains("msiexec", StringComparison.OrdinalIgnoreCase) ? "" : Split(command).File;
        foreach (var p in new[] { location.Trim('"'), FolderOf(icon), FolderOf(uninstaller) })
            if (IsOwnFolder(p)) return Path.TrimEndingDirectorySeparator(Path.GetFullPath(p));
        return null;
    }

    static string FolderOf(string file) => Path.IsPathFullyQualified(file) ? Path.GetDirectoryName(file) ?? "" : "";

    /// <summary>Tìm app theo đường dẫn mà WindowList.GetLaunchPath trả về.</summary>
    public static InstalledApp? Find(List<InstalledApp> apps, string launchPath)
    {
        int web = launchPath.IndexOf("_crx_", StringComparison.Ordinal);
        if (web >= 0)
        {
            // Chrome bỏ bớt đoạn giữa của mã khi mã quá dài, nên so phần đầu và phần cuối.
            var id = launchPath[(web + 5)..];
            return apps.Find(a => a.IsWebApp && Regex.Match(a.UninstallCommand, @"--uninstall-app-id=(\w+)").Groups[1].Value is var full
                && full.Length >= id.Length && Enumerable.Range(0, id.Length + 1).Any(i => full.StartsWith(id[..i]) && full.EndsWith(id[i..])));
        }
        return apps.Where(a => !a.IsWebApp && a.Folder != null && IsInside(launchPath, a.Folder)).MaxBy(a => a.Folder!.Length);
    }

    // ---------- Chạy trình gỡ ----------

    public static void Run(InstalledApp app)
    {
        var (file, arguments) = Split(app.UninstallCommand);
        // Nhiều app ghi /I (mở bảng cài lại) thay vì /X (gỡ).
        if (Path.GetFileNameWithoutExtension(file).Equals("msiexec", StringComparison.OrdinalIgnoreCase))
            arguments = Regex.Replace(arguments, @"/I\s*(?=\{)", "/X", RegexOptions.IgnoreCase);
        Process.Start(new ProcessStartInfo(file, arguments) { UseShellExecute = true })?.Dispose();
    }

    /// <summary>Tách lệnh thành file và tham số. Nhiều app ghi đường dẫn có dấu cách mà không có ngoặc kép.</summary>
    public static (string File, string Arguments) Split(string command)
    {
        command = Environment.ExpandEnvironmentVariables(command.Trim());
        if (command.StartsWith('"') && command.IndexOf('"', 1) is > 0 and var quote) return (command[1..quote], command[(quote + 1)..].Trim());
        foreach (Match m in Regex.Matches(command, @"\.exe(?=\s|$)", RegexOptions.IgnoreCase))
            if (File.Exists(command[..(m.Index + 4)])) return (command[..(m.Index + 4)], command[(m.Index + 4)..].Trim());
        int space = command.IndexOf(' ');
        return space < 0 ? (command, "") : (command[..space], command[space..].Trim());
    }

    // ---------- Tìm thư mục sót ----------

    /// <summary>Tên chung chung, không nói lên đó là app nào.</summary>
    static readonly HashSet<string> Generic = ["application", "app", "bin", "browser", "client", "common", "current", "data", "install", "installer",
        "launcher", "main", "program", "setup", "uninst", "uninstall", "uninstaller", "update", "updater", "x64", "x86", "win32", "win64"];

    /// <summary>Thư mục dùng chung của hãng hoặc của Windows: không bao giờ đưa ra để xóa.</summary>
    static readonly HashSet<string> Shared = ["adobe", "amd", "apple", "commonfiles", "google", "intel", "microsoft", "microsoftnet", "mozilla", "nvidia",
        "nvidiacorporation", "packagecache", "packages", "programs", "temp", "windows", "windowsapps", "windowsnt"];

    static string Special(Environment.SpecialFolder f) => Environment.GetFolderPath(f);

    static string[] DataRoots => [
        Special(Environment.SpecialFolder.ApplicationData),
        Special(Environment.SpecialFolder.LocalApplicationData),
        Path.Combine(Special(Environment.SpecialFolder.LocalApplicationData), "Programs"),
        Path.Combine(Special(Environment.SpecialFolder.UserProfile), @"AppData\LocalLow"),
        Special(Environment.SpecialFolder.CommonApplicationData),
        Special(Environment.SpecialFolder.ProgramFiles),
        Special(Environment.SpecialFolder.ProgramFilesX86)];

    static string[] PersonalRoots => [
        Special(Environment.SpecialFolder.MyDocuments),
        Path.Combine(Special(Environment.SpecialFolder.MyDocuments), "My Games"),
        Path.Combine(Special(Environment.SpecialFolder.UserProfile), "Saved Games")];

    public static List<Leftover> FindLeftovers(InstalledApp app, List<InstalledApp> others) =>
        FindLeftovers(app, others, DataRoots, PersonalRoots, Special(Environment.SpecialFolder.UserProfile));

    /// <param name="others">App vẫn còn trên máy. Thư mục mà app khác có thể đang dùng thì bỏ qua.</param>
    /// <param name="profile">Ở đây chỉ xét thư mục bắt đầu bằng dấu chấm, ví dụ .ollama.</param>
    public static List<Leftover> FindLeftovers(InstalledApp app, List<InstalledApp> others, string[] dataRoots, string[] personalRoots, string profile)
    {
        if (app.IsWebApp) return [];
        var found = new List<Leftover>();
        var title = Key(CleanName(app.Name));
        var publisher = Key(app.Publisher);
        var folderName = app.Folder == null ? "" : Key(Path.GetFileName(app.Folder));
        var exe = app.IconPath?.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) == true ? Key(Path.GetFileNameWithoutExtension(app.IconPath)) : "";
        others = others.Where(o => !o.IsWebApp).ToList();
        var otherNames = others.SelectMany(o => new[] { Key(CleanName(o.Name)), o.Folder == null ? "" : Key(Path.GetFileName(o.Folder)) }).Where(Usable).ToHashSet();

        Reason? Match(string key)
        {
            if (!Usable(key) || otherNames.Contains(key)) return null;
            // Tên này nằm trong tên app khác ("Copilot" và "GitHub Copilot CLI") thì không dám chắc là của ai.
            if (key == title || key == folderName) return otherNames.Any(o => o.Contains(key)) ? Reason.SimilarName : Reason.SameName;
            if (key == exe) return Reason.SameExeName;
            // "Zalo" -> "ZaloPC". Tên của app khác khớp dài hơn thì thư mục là của app đó.
            bool similar = title.Length >= 4 && key.StartsWith(title) && !otherNames.Any(o => o.Length > title.Length && key.StartsWith(o));
            return similar ? Reason.SimilarName : null;
        }

        void Add(string path, Reason reason, bool personal)
        {
            if (!IsOwnFolder(path) || found.Any(f => IsInside(path, f.Path))) return;
            if (others.Any(o => o.Folder != null && IsInside(o.Folder, path))) return; // app khác đang cài trong đó
            if (IsInside(Environment.ProcessPath!, path)) return; // chính app này
            found.RemoveAll(f => IsInside(f.Path, path));
            found.Add(new(path, reason, personal));
        }

        if (app.Folder != null && Directory.Exists(app.Folder)) Add(app.Folder, Reason.InstallFolder, false);
        foreach (var root in dataRoots)
            foreach (var dir in Folders(root))
            {
                var key = Key(Path.GetFileName(dir));
                if (Match(key) is { } reason) Add(dir, reason, false);
                // Thư mục của hãng, ví dụ Google\Chrome: chỉ xét thư mục con, không lấy cả thư mục hãng.
                if (key.Length < 3 || !publisher.StartsWith(key)) continue;
                foreach (var sub in Folders(dir))
                {
                    var subKey = Key(Path.GetFileName(sub));
                    if (Usable(subKey) && !otherNames.Contains(subKey) && !otherNames.Contains(key + subKey) && (subKey == title || key + subKey == title || subKey == folderName))
                        Add(sub, Reason.PublisherAndName, false);
                }
            }
        foreach (var dir in Folders(profile).Where(d => Path.GetFileName(d).StartsWith('.')))
            if (Match(Key(Path.GetFileName(dir))) is { } reason) Add(dir, reason, false);
        foreach (var root in personalRoots)
            foreach (var dir in Folders(root))
                if (Match(Key(Path.GetFileName(dir))) is { } reason && reason != Reason.SimilarName) Add(dir, reason, true);
        return found.OrderBy(f => f.Personal).ThenBy(f => f.Reason).ToList();
    }

    /// <summary>Dung lượng và lần sửa gần nhất, không đi vào thư mục liên kết.</summary>
    public static (long Bytes, DateTime? Newest) Measure(string folder)
    {
        long bytes = 0;
        DateTime? newest = null;
        var options = new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true, AttributesToSkip = FileAttributes.ReparsePoint };
        foreach (var f in new DirectoryInfo(folder).EnumerateFiles("*", options))
        {
            bytes += f.Length;
            if (newest == null || f.LastWriteTime > newest) newest = f.LastWriteTime;
        }
        return (bytes, newest);
    }

    static IEnumerable<string> Folders(string root) => !Directory.Exists(root) ? [] :
        Directory.EnumerateDirectories(root, "*", new EnumerationOptions { IgnoreInaccessible = true, AttributesToSkip = FileAttributes.ReparsePoint });

    /// <summary>Chỉ giữ chữ và số, bỏ dấu, viết thường: "Cốc Cốc" và "CocCoc" là một.</summary>
    public static string Key(string name)
    {
        var s = new StringBuilder();
        foreach (char c in name.Normalize(NormalizationForm.FormD))
            if (char.IsLetterOrDigit(c)) s.Append(c is 'đ' or 'Đ' ? 'd' : char.ToLowerInvariant(c));
        return s.ToString();
    }

    /// <summary>Bỏ số phiên bản và phần trong ngoặc: "WinRAR 7.30 (x64)" -> "WinRAR".</summary>
    public static string CleanName(string name)
    {
        name = Regex.Replace(name, @"\([^)]*\)", " ");
        name = Regex.Replace(name, @"\s+(-\s+)?((version|phiên bản)\s+)?v?\d+(\.\d+)+.*$", "", RegexOptions.IgnoreCase);
        return name.Trim();
    }

    static bool Usable(string key) => key.Length >= 3 && key.Any(char.IsLetter) && !Generic.Contains(key) && !Shared.Contains(key) && !key.StartsWith("unins0");

    public static bool IsInside(string path, string folder) =>
        path.Equals(folder, StringComparison.OrdinalIgnoreCase) || path.StartsWith(Path.TrimEndingDirectorySeparator(folder) + @"\", StringComparison.OrdinalIgnoreCase);

    /// <summary>Chốt an toàn: không phải gốc ổ đĩa, thư mục Windows, thư mục dùng chung, hay thư mục chứa các chỗ đó.</summary>
    public static bool IsOwnFolder(string path)
    {
        if (!Path.IsPathFullyQualified(path) || path.StartsWith(@"\\")) return false;
        path = Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
        if (Path.GetDirectoryName(path) == null || Shared.Contains(Key(Path.GetFileName(path)))) return false;
        if (new[] { Special(Environment.SpecialFolder.Windows), Path.Combine(Special(Environment.SpecialFolder.CommonApplicationData), "Package Cache"),
                Special(Environment.SpecialFolder.CommonProgramFiles), Special(Environment.SpecialFolder.CommonProgramFilesX86) }.Any(d => IsInside(path, d))) return false;
        return !DataRoots.Concat(PersonalRoots).Append(Special(Environment.SpecialFolder.DesktopDirectory)).Any(root => IsInside(root, path));
    }

    // ---------- Chuyển vào Thùng rác ----------

    /// <summary>
    /// Windows tự hỏi quyền quản trị khi cần, và hỏi lại nếu thư mục quá lớn so với Thùng rác (sẽ bị xóa hẳn).
    /// Thư mục nào không chuyển được thì vẫn nằm chỗ cũ. Gọi từ luồng STA.
    /// </summary>
    public static void Recycle(IEnumerable<string> folders, IntPtr owner)
    {
        var op = new SHFILEOPSTRUCT
        {
            hwnd = owner, wFunc = 3, // FO_DELETE
            pFrom = string.Join('\0', folders) + "\0\0",
            fFlags = 0x40 | 0x10 | 0x4000, // ALLOWUNDO: vào Thùng rác | NOCONFIRMATION | WANTNUKEWARNING: hỏi nếu phải xóa hẳn
        };
        SHFileOperation(ref op);
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct SHFILEOPSTRUCT
    {
        public IntPtr hwnd; public uint wFunc; public string pFrom; public string? pTo; public ushort fFlags;
        public int fAnyOperationsAborted; public IntPtr hNameMappings; public string? lpszProgressTitle;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SHFileOperation(ref SHFILEOPSTRUCT op);
}
