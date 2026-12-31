using System.Runtime.InteropServices;

namespace TaskbarDao.Services;

/// <summary>Ẩn và khôi phục taskbar gốc của Windows. Không sửa file hệ thống.</summary>
internal static class NativeTaskbar
{
    const int AbmGetState = 4, AbmSetState = 10;
    const int AutoHide = 1;
    const int SwHide = 0, SwShowNoActivate = 8;

    static IntPtr Handle => Native.FindWindow("Shell_TrayWnd", null);

    /// <summary>Trạng thái hiện tại (1 = đang bật tự ẩn), để trả lại lúc thoát.</summary>
    public static int GetState()
    {
        var d = NewData();
        return (int)Native.SHAppBarMessage(AbmGetState, ref d);
    }

    static void SetState(int state)
    {
        var d = NewData();
        d.lParam = state;
        Native.SHAppBarMessage(AbmSetState, ref d);
    }

    public static bool IsVisible => Handle is var h && h != IntPtr.Zero && Native.IsWindowVisible(h);

    /// <summary>Bật tự ẩn để taskbar gốc nhường chỗ, rồi ẩn hẳn cửa sổ của nó.</summary>
    public static void Hide()
    {
        if (Handle == IntPtr.Zero) return; // Explorer đang khởi động lại
        if ((GetState() & AutoHide) == 0) SetState(AutoHide);
        Native.ShowWindow(Handle, SwHide);
    }

    /// <summary>Hiện tạm để dùng khay hệ thống.</summary>
    public static void ShowTemporarily()
    {
        SetState(0);
        Native.ShowWindow(Handle, SwShowNoActivate);
    }

    /// <summary>Chuột đang ở trên taskbar gốc, hoặc bảng của Explorer (khay, lịch...) đang mở.</summary>
    public static bool IsInUse()
    {
        if (Native.GetWindowRect(Handle, out var r) && Native.GetCursorPos(out var p)
            && p.X >= r.Left && p.X < r.Right && p.Y >= r.Top && p.Y < r.Bottom) return true;
        return Native.Class(Native.GetForegroundWindow()) is "Shell_TrayWnd" or "NotifyIconOverflowWindow"
            or "TopLevelWindowForOverflowXamlIsland" or "XamlExplorerHostIslandWindow" or "ControlCenterWindow"
            or "#32768"; // menu chuột phải của biểu tượng khay
    }

    public static void Restore(int originalState)
    {
        Native.ShowWindow(Handle, SwShowNoActivate);
        SetState(originalState);
    }

    static Native.APPBARDATA NewData() => new() { cbSize = Marshal.SizeOf<Native.APPBARDATA>(), hWnd = Handle };
}
