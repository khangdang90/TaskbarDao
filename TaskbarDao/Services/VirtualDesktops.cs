using System.Diagnostics;
using Microsoft.Win32;

namespace TaskbarDao.Services;

/// <summary>Đọc danh sách desktop ảo từ registry. Windows không có API công khai cho việc này.</summary>
internal static class VirtualDesktops
{
    const string Root = @"Software\Microsoft\Windows\CurrentVersion\Explorer\VirtualDesktops";
    static readonly int Session = GetSession();

    static int GetSession() { using var p = Process.GetCurrentProcess(); return p.SessionId; }

    /// <summary>Số desktop và vị trí đang đứng (từ 0). Null khi không đọc được.</summary>
    public static (int Count, int Current)? Get()
    {
        using var root = Registry.CurrentUser.OpenSubKey(Root);
        if (root?.GetValue("VirtualDesktopIDs") is not byte[] ids || ids.Length < 16) return null;
        // Windows 11 để ở khóa gốc, Windows 10 để theo phiên đăng nhập.
        var current = root.GetValue("CurrentVirtualDesktop") as byte[];
        if (current == null)
        {
            using var s = Registry.CurrentUser.OpenSubKey(
                $@"Software\Microsoft\Windows\CurrentVersion\Explorer\SessionInfo\{Session}\VirtualDesktops");
            current = s?.GetValue("CurrentVirtualDesktop") as byte[];
        }
        if (current == null) return null;
        for (int i = 0; i + 16 <= ids.Length; i += 16)
            if (ids.AsSpan(i, 16).SequenceEqual(current)) return (ids.Length / 16, i / 16);
        return null;
    }

    /// <summary>Chuyển bằng Ctrl+Win+mũi tên, lặp lại tới desktop cần đến.</summary>
    public static async Task SwitchToAsync(int target)
    {
        if (Get() is not { } now) return;
        int steps = target - now.Current;
        for (int i = 0; i < Math.Abs(steps); i++)
        {
            Native.PressKeys(0x11, 0x5B, (ushort)(steps > 0 ? 0x27 : 0x25));
            await Task.Delay(120);
        }
    }
}
