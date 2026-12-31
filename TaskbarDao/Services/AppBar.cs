using System.Runtime.InteropServices;

namespace TaskbarDao.Services;

/// <summary>Đăng ký thanh với Windows để cửa sổ phóng to không che lên nó.</summary>
internal sealed class AppBar(IntPtr hwnd)
{
    const int AbmNew = 0, AbmRemove = 1, AbmSetPos = 3, EdgeBottom = 3;
    public const int CallbackMessage = 0x8001;      // WM_APP + 1
    public const int PosChanged = 1, FullScreenApp = 2;

    /// <summary>Giữ chỗ ở đáy màn hình chính. Đơn vị: pixel thật.</summary>
    public Native.RECT Reserve(int height)
    {
        var d = NewData();
        d.uCallbackMessage = CallbackMessage;
        Native.SHAppBarMessage(AbmNew, ref d); // đã đăng ký rồi thì Windows bỏ qua
        int w = Native.GetSystemMetrics(0), h = Native.GetSystemMetrics(1);
        d.uEdge = EdgeBottom;
        d.rc = new Native.RECT { Left = 0, Top = h - height, Right = w, Bottom = h };
        Native.SHAppBarMessage(AbmSetPos, ref d);
        // Taskbar gốc đã ẩn nên luôn bám sát đáy màn hình.
        return new Native.RECT { Left = 0, Top = h - height, Right = w, Bottom = h };
    }

    public void Remove()
    {
        var d = NewData();
        Native.SHAppBarMessage(AbmRemove, ref d);
    }

    Native.APPBARDATA NewData() => new() { cbSize = Marshal.SizeOf<Native.APPBARDATA>(), hWnd = hwnd };
}
