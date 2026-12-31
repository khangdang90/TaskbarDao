using Microsoft.Win32;

namespace TaskbarDao.Services;

/// <summary>Tự chạy khi đăng nhập Windows. Chỉ ghi cho tài khoản hiện tại, không cần quyền quản trị.</summary>
internal static class Autostart
{
    const string Name = "TaskbarDao";
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    // Task Manager ghi vào đây khi người dùng tắt app ở thẻ Startup.
    const string ApprovedKey = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";

    static string Command => $"\"{Environment.ProcessPath}\"";

    /// <summary>Đang bật cho đúng file exe này. Chép exe sang chỗ khác thì phải bật lại.</summary>
    public static bool IsEnabled()
    {
        using var run = Registry.CurrentUser.OpenSubKey(RunKey);
        if (!string.Equals(run?.GetValue(Name) as string, Command, StringComparison.OrdinalIgnoreCase)) return false;
        using var approved = Registry.CurrentUser.OpenSubKey(ApprovedKey);
        return approved?.GetValue(Name) is not byte[] { Length: > 0 } b || (b[0] & 1) == 0; // số lẻ = bị tắt
    }

    public static void Set(bool on)
    {
        using var run = Registry.CurrentUser.CreateSubKey(RunKey);
        if (!on) { run.DeleteValue(Name, false); return; }
        run.SetValue(Name, Command);
        using var approved = Registry.CurrentUser.OpenSubKey(ApprovedKey, true);
        approved?.DeleteValue(Name, false);
    }
}
