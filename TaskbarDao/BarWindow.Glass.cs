using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using TaskbarDao.Services;

namespace TaskbarDao;

/// <summary>Áp tấm kính lỏng lên ba đảo.</summary>
public partial class BarWindow
{
    readonly Dictionary<Border, Rect> _glassAreas = [];
    Glass? _glass;
    object? _glassKey;

    /// <summary>Đổi hình nền, độ phân giải hoặc chỗ đứng của thanh thì làm kính mới.</summary>
    async Task UpdateGlass()
    {
        if (!Native.GetWindowRect(_hwnd, out var r)) return;
        var area = new Rect(r.Left, r.Top, r.Right - r.Left, r.Bottom - r.Top);
        var wallpaper = Wallpaper.Current();
        double scale = Native.GetDpiForWindow(_hwnd) / 96.0;
        var screen = new Rect(0, 0, Native.GetSystemMetrics(0), Native.GetSystemMetrics(1));
        var all = new Rect(Native.GetSystemMetrics(76), Native.GetSystemMetrics(77), Native.GetSystemMetrics(78), Native.GetSystemMetrics(79));
        var key = (area, wallpaper, scale, screen, all);
        if (key.Equals(_glassKey)) return;
        var picture = await Task.Run(() => Glass.Load(wallpaper, screen, all));
        _glass = Glass.Behind(area, wallpaper, picture, screen, all, scale);
        if (_glassKey == null) LayoutUpdated += (_, _) => DrawGlass(); // đảo dài ra hay ngắn lại
        _glassKey = key;
        _glassAreas.Clear();
        DrawGlass();
    }

    void DrawGlass()
    {
        double scale = Native.GetDpiForWindow(_hwnd) / 96.0;
        foreach (var island in new[] { LeftIsland, MiddleIsland, RightIsland })
        {
            var p = island.TranslatePoint(new Point(), this);
            var a = new Rect(Math.Round(p.X * scale), Math.Round(p.Y * scale), Math.Round(island.ActualWidth * scale), Math.Round(island.ActualHeight * scale));
            if (a.Width < 1 || a.Height < 1 || _glassAreas.GetValueOrDefault(island) == a) continue;
            _glassAreas[island] = a;
            island.Background = new ImageBrush(_glass!.Render((int)a.X, (int)a.Y, (int)a.Width, (int)a.Height)) { Stretch = Stretch.Fill };
        }
    }
}
