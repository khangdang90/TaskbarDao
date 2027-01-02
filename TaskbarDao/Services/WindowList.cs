using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace TaskbarDao.Services;

/// <summary>Liệt kê cửa sổ giống Alt+Tab, lấy icon và đường dẫn app.</summary>
public static class WindowList
{
    const int WmGetIcon = 0x7F, WmClose = 0x10, SwMinimize = 6, SwRestore = 9;
    const int DwmaCloaked = 14;

    public static List<IntPtr> GetWindows()
    {
        var result = new List<IntPtr>();
        Native.EnumWindows((h, _) => { if (IsAppWindow(h)) result.Add(h); return true; }, IntPtr.Zero);
        return result;
    }

    static bool IsAppWindow(IntPtr h)
    {
        if (!Native.IsWindowVisible(h)) return false;
        long ex = Native.GetWindowLongPtr(h, -20).ToInt64();
        bool toolWindow = (ex & 0x80) != 0, appWindow = (ex & 0x40000) != 0, noActivate = (ex & 0x08000000) != 0;
        if (toolWindow || (noActivate && !appWindow)) return false;
        if (Native.GetWindow(h, 4) != IntPtr.Zero && !appWindow) return false; // có cửa sổ chủ
        // Cloaked = app Store đang ngủ, hoặc cửa sổ ở desktop ảo khác.
        Native.DwmGetWindowAttribute(h, DwmaCloaked, out int cloaked, 4);
        if (cloaked != 0) return false;
        return Native.Text(h).Length > 0 && Native.Class(h) != "Progman";
    }

    /// <summary>Bấm vào nút app: đang ở trước thì thu nhỏ, ngược lại thì đưa lên trước.</summary>
    public static void Toggle(IntPtr h, IntPtr foreground)
    {
        if (h == foreground && !Native.IsIconic(h)) { Native.ShowWindowAsync(h, SwMinimize); return; }
        if (Native.IsIconic(h)) Native.ShowWindowAsync(h, SwRestore);
        Native.SetForegroundWindow(h);
    }

    public static void Close(IntPtr h) => Native.PostMessage(h, WmClose, IntPtr.Zero, IntPtr.Zero);

    /// <summary>
    /// Đường dẫn để mở lại app: "shell:AppsFolder\..." với app Store và web app, file .exe với app thường.
    /// </summary>
    public static string? GetLaunchPath(IntPtr h)
    {
        Native.GetWindowThreadProcessId(h, out uint pid);
        var process = OpenProcess(0x1000, false, pid); // chỉ xin quyền xem thông tin
        if (process == IntPtr.Zero) return null;
        try
        {
            var id = new StringBuilder(512);
            uint n = (uint)id.Capacity;
            if (GetApplicationUserModelId(process, ref n, id) == 0) return @"shell:AppsFolder\" + id;
            if (Native.Class(h) == "ApplicationFrameWindow")
                return GetWindowAppId(h) is { } appId ? @"shell:AppsFolder\" + appId : null;
            // Web app của Chrome, Edge, Cốc Cốc chạy chung một file .exe, chỉ khác nhau ở mã của cửa sổ.
            if (GetWindowAppId(h) is { } webApp && IsWebAppId(webApp) && GetName(@"shell:AppsFolder\" + webApp) != null)
                return @"shell:AppsFolder\" + webApp;
            var path = new StringBuilder(1024);
            n = (uint)path.Capacity;
            return QueryFullProcessImageName(process, 0, path, ref n) ? path.ToString() : null;
        }
        finally { CloseHandle(process); }
    }

    /// <summary>Mã riêng của web app: có "._crx_" nếu cài từ trình duyệt, dạng "gói!app" nếu cài từ Store (như Facebook).</summary>
    public static bool IsWebAppId(string id) => id.Contains("._crx_") || id.Contains('!');

    /// <summary>Icon (HICON) cửa sổ đang dùng, Zero nếu không có.</summary>
    public static IntPtr GetIconHandle(IntPtr h)
    {
        foreach (int kind in new[] { 1, 2, 0 }) // lớn, nhỏ (hệ thống), nhỏ
        {
            Native.SendMessageTimeout(h, WmGetIcon, kind, IntPtr.Zero, 2, 50, out var icon);
            if (icon != IntPtr.Zero) return icon;
        }
        return Native.GetClassLongPtr(h, -14);
    }

    public static ImageSource? GetIcon(IntPtr h, IntPtr icon)
    {
        // App Store: cửa sổ không giữ icon riêng nên lấy theo gói.
        var launch = GetLaunchPath(h);
        if (launch?.StartsWith("shell:") == true && GetIcon(launch) is { } packaged) return packaged;

        if (icon != IntPtr.Zero && FromIcon(icon) is { } own && !IsBlank(own)) return own;
        return launch == null ? null : GetIcon(launch);
    }

    /// <summary>Ảnh trong suốt hoàn toàn, tức là nhìn vào không thấy gì.</summary>
    public static bool IsBlank(BitmapSource image)
    {
        var bgra = new FormatConvertedBitmap(image, PixelFormats.Bgra32, null, 0);
        var px = new byte[bgra.PixelWidth * bgra.PixelHeight * 4];
        bgra.CopyPixels(px, bgra.PixelWidth * 4, 0);
        for (int i = 3; i < px.Length; i += 4) if (px[i] != 0) return false;
        return true;
    }

    static BitmapSource? FromIcon(IntPtr icon)
    {
        try
        {
            var b = Imaging.CreateBitmapSourceFromHIcon(icon, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
            b.Freeze();
            return b;
        }
        catch (Exception e) when (e is COMException or ArgumentException) { return null; } // icon vừa bị app hủy
    }

    /// <summary>Icon của file hoặc app Store, lấy qua shell.</summary>
    public static ImageSource? GetIcon(string path)
    {
        var iid = typeof(IShellItemImageFactory).GUID;
        if (SHCreateItemFromParsingName(path, IntPtr.Zero, ref iid, out var factory) != 0) return null;
        try
        {
            if (factory.GetImage(new SIZE { cx = 48, cy = 48 }, 4, out var bitmap) != 0) return null; // 4 = chỉ lấy icon
            try { return FromBitmap(bitmap); }
            finally { DeleteObject(bitmap); }
        }
        finally { Marshal.ReleaseComObject(factory); }
    }

    /// <summary>Tên Windows hiện cho file hoặc app trong shell:AppsFolder; null nếu không có trên máy.</summary>
    public static string? GetName(string path)
    {
        var iid = typeof(IShellItemImageFactory).GUID;
        if (SHCreateItemFromParsingName(path, IntPtr.Zero, ref iid, out var item) != 0) return null;
        try { return ((IShellItem)item).GetDisplayName(0, out var name) == 0 ? name : null; } // 0 = tên hiển thị
        finally { Marshal.ReleaseComObject(item); }
    }

    /// <summary>Chuyển HBITMAP 32-bit sang ảnh WPF mà vẫn giữ nền trong suốt.</summary>
    static BitmapSource? FromBitmap(IntPtr hbitmap)
    {
        var info = new BITMAPINFOHEADER { biSize = 40 };
        var dc = CreateCompatibleDC(IntPtr.Zero);
        try
        {
            GetDIBits(dc, hbitmap, 0, 0, null, ref info, 0); // lần 1: hỏi kích thước
            int w = info.biWidth, hgt = Math.Abs(info.biHeight);
            if (w == 0 || hgt == 0) return null;
            info = new BITMAPINFOHEADER { biSize = 40, biWidth = w, biHeight = -hgt, biPlanes = 1, biBitCount = 32 };
            var px = new byte[w * hgt * 4];
            GetDIBits(dc, hbitmap, 0, (uint)hgt, px, ref info, 0);
            var b = BitmapSource.Create(w, hgt, 96, 96, PixelFormats.Pbgra32, null, px, w * 4);
            b.Freeze();
            return b;
        }
        finally { DeleteDC(dc); }
    }

    static string? GetWindowAppId(IntPtr h)
    {
        var iid = typeof(IPropertyStore).GUID;
        if (SHGetPropertyStoreForWindow(h, ref iid, out var store) != 0) return null;
        try
        {
            var key = new PROPERTYKEY { fmtid = new Guid("9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3"), pid = 5 };
            if (store.GetValue(ref key, out var value) != 0) return null;
            try { return value.vt == 31 ? Marshal.PtrToStringUni(value.p) : null; } // 31 = chuỗi Unicode
            finally { PropVariantClear(ref value); }
        }
        finally { Marshal.ReleaseComObject(store); }
    }

    [StructLayout(LayoutKind.Sequential)] struct SIZE { public int cx, cy; }
    [StructLayout(LayoutKind.Sequential)] struct PROPERTYKEY { public Guid fmtid; public uint pid; }
    [StructLayout(LayoutKind.Sequential)] struct PROPVARIANT { public ushort vt, r1, r2, r3; public IntPtr p, p2; }
    [StructLayout(LayoutKind.Sequential)]
    struct BITMAPINFOHEADER
    {
        public int biSize, biWidth, biHeight;
        public short biPlanes, biBitCount;
        public int biCompression, biSizeImage, biXPelsPerMeter, biYPelsPerMeter, biClrUsed, biClrImportant;
        public int mask0, mask1, mask2, mask3; // chỗ trống cho bảng màu, GetDIBits có thể ghi vào
    }

    [ComImport, Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IShellItemImageFactory { [PreserveSig] int GetImage(SIZE size, int flags, out IntPtr bitmap); }

    [ComImport, Guid("43826d1e-e718-42ee-bc55-a1e261c37bfe"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IShellItem
    {
        [PreserveSig] int BindToHandler(IntPtr ctx, ref Guid handler, ref Guid iid, out IntPtr result);
        [PreserveSig] int GetParent(out IntPtr parent);
        [PreserveSig] int GetDisplayName(uint kind, [MarshalAs(UnmanagedType.LPWStr)] out string name);
    }

    [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IPropertyStore
    {
        [PreserveSig] int GetCount(out uint n);
        [PreserveSig] int GetAt(uint i, out PROPERTYKEY key);
        [PreserveSig] int GetValue(ref PROPERTYKEY key, out PROPVARIANT value);
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    static extern int SHCreateItemFromParsingName(string path, IntPtr ctx, ref Guid iid, out IShellItemImageFactory item);
    [DllImport("shell32.dll")]
    static extern int SHGetPropertyStoreForWindow(IntPtr h, ref Guid iid, out IPropertyStore store);
    [DllImport("ole32.dll")] static extern int PropVariantClear(ref PROPVARIANT v);
    [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr o);
    [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
    [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
    [DllImport("gdi32.dll")]
    static extern int GetDIBits(IntPtr dc, IntPtr bmp, uint start, uint lines, byte[]? bits, ref BITMAPINFOHEADER info, uint usage);
    [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(uint access, bool inherit, uint pid);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    static extern int GetApplicationUserModelId(IntPtr process, ref uint length, StringBuilder id);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, EntryPoint = "QueryFullProcessImageNameW")]
    static extern bool QueryFullProcessImageName(IntPtr process, uint flags, StringBuilder path, ref uint size);
}
