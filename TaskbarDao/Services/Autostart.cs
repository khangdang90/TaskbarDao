using Microsoft.Win32;
using Windows.ApplicationModel;

namespace TaskbarDao.Services;

/// <summary>
/// Tự chạy khi đăng nhập Windows. Chỉ ghi cho tài khoản hiện tại, không cần quyền quản trị.
/// Bản thường ghi vào registry; bản Store dùng StartupTask khai báo trong store/AppxManifest.xml.
/// </summary>
internal static class Autostart
{
    const string Name = "TaskbarDao";
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    // Task Manager ghi vào đây khi người dùng tắt app ở thẻ Startup.
    const string ApprovedKey = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";

    static string Command => $"\"{Environment.ProcessPath}\"";

    public static async Task<bool> IsEnabledAsync() => StoreApp.IsStore
        ? (await StartupTask.GetAsync(Name)).State is StartupTaskState.Enabled or StartupTaskState.EnabledByPolicy
        : IsEnabled();

    public static async Task SetAsync(bool on)
    {
        if (!StoreApp.IsStore) { Set(on); return; }
        var task = await StartupTask.GetAsync(Name);
        if (on) await task.RequestEnableAsync(); else task.Disable();
    }

    /// <summary>Đang bật cho đúng file exe này. Chép exe sang chỗ khác thì phải bật lại.</summary>
    static bool IsEnabled()
    {
        using var run = Registry.CurrentUser.OpenSubKey(RunKey);
        if (!string.Equals(run?.GetValue(Name) as string, Command, StringComparison.OrdinalIgnoreCase)) return false;
        using var approved = Registry.CurrentUser.OpenSubKey(ApprovedKey);
        return approved?.GetValue(Name) is not byte[] { Length: > 0 } b || (b[0] & 1) == 0; // số lẻ = bị tắt
    }

    static void Set(bool on)
    {
        using var run = Registry.CurrentUser.CreateSubKey(RunKey);
        if (!on) { run.DeleteValue(Name, false); return; }
        run.SetValue(Name, Command);
        using var approved = Registry.CurrentUser.OpenSubKey(ApprovedKey, true);
        approved?.DeleteValue(Name, false);
    }
}
