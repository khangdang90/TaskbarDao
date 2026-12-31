using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Automation;

namespace TaskbarDao.Services;

/// <summary>Ẩn và khôi phục taskbar gốc của Windows. Không sửa file hệ thống.</summary>
internal static class NativeTaskbar
{
    const int AbmGetState = 4, AbmSetState = 10;
    const int AutoHide = 1;
    const int SwHide = 0, SwShowNoActivate = 8;

    static IntPtr Handle => Native.FindWindow("Shell_TrayWnd", null);

    // Có file này nghĩa là taskbar gốc đang bị app ẩn; nội dung là trạng thái trước khi ẩn.
    static readonly string StatePath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "TaskbarDao", "taskbar-state.txt");

    /// <summary>
    /// Ghi nhớ trạng thái gốc trước khi ẩn. File còn sót lại từ lần tắt máy đột ngột thì tin theo file,
    /// vì lúc đó Windows vẫn đang giữ chế độ tự ẩn do app bật.
    /// </summary>
    public static int RememberState()
    {
        if (File.Exists(StatePath) && int.TryParse(File.ReadAllText(StatePath), out int saved)) return saved;
        int state = GetState();
        Directory.CreateDirectory(Path.GetDirectoryName(StatePath)!);
        File.WriteAllText(StatePath, state.ToString());
        return state;
    }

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

    static IntPtr HiddenIcons => Native.FindWindow("TopLevelWindowForOverflowXamlIsland", null);

    public static bool HiddenIconsOpen => Native.IsWindowVisible(HiddenIcons);

    /// <summary>
    /// Mở bảng icon ẩn của Windows 11. Nút mũi tên chỉ tồn tại khi taskbar gốc đang hiện,
    /// nên phải hiện nó trong chốc lát; bên gọi ẩn lại sau đó.
    /// Trả về Zero nếu không mở được (Windows 10, hoặc không có icon ẩn nào).
    /// </summary>
    public static IntPtr OpenHiddenIcons()
    {
        var taskbar = Handle;
        if (taskbar == IntPtr.Zero || HiddenIcons == IntPtr.Zero) return IntPtr.Zero;
        ShowTemporarily(); // đang ở chế độ tự ẩn thì bảng không mở được
        var arrow = new PropertyCondition(AutomationElement.ClassNameProperty, "SystemTray.NormalButton");
        var time = Stopwatch.StartNew();
        try
        {
            AutomationElement? button = null;
            while (button == null && time.ElapsedMilliseconds < 1000)
            {
                button = AutomationElement.FromHandle(taskbar).FindFirst(TreeScope.Descendants, arrow);
                if (button == null) Thread.Sleep(15);
            }
            if (button == null) return IntPtr.Zero;
            ((InvokePattern)button.GetCurrentPattern(InvokePattern.Pattern)).Invoke();
            while (!HiddenIconsOpen && time.ElapsedMilliseconds < 2000) Thread.Sleep(15);
        }
        catch (ElementNotAvailableException) { } // Explorer vẽ lại taskbar đúng lúc đó
        return HiddenIconsOpen ? HiddenIcons : IntPtr.Zero;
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
        return Native.Class(Native.GetForegroundWindow()) is "NotifyIconOverflowWindow"
            or "TopLevelWindowForOverflowXamlIsland" or "XamlExplorerHostIslandWindow" or "ControlCenterWindow"
            or "#32768"; // menu chuột phải của biểu tượng khay
    }

    public static void Restore(int originalState)
    {
        Native.ShowWindow(Handle, SwShowNoActivate);
        SetState(originalState);
        if (Handle != IntPtr.Zero) File.Delete(StatePath); // Explorer đã tắt trước thì giữ file cho lần mở sau
    }

    static Native.APPBARDATA NewData() => new() { cbSize = Marshal.SizeOf<Native.APPBARDATA>(), hWnd = Handle };
}
