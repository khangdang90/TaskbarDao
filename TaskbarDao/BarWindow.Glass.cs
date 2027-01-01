using System.IO;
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
        var background = new FileInfo(_config.BackgroundImage == "" ? "*" : _config.BackgroundImage);
        var key = (area, wallpaper, scale, screen, all, background.FullName, background.Exists ? background.LastWriteTimeUtc : default);
        if (key.Equals(_glassKey)) return;
        int Px(double dip) => (int)Math.Round(dip * scale);
        // Các đảo cao 46, cách mép trái 8 và mép trên 5 (xem BarWindow.xaml).
        _glass = await Task.Run(() => background.Exists && Glass.LoadPicture(background.FullName, Px(46)) is { } own
            ? Glass.FromPicture(own, (int)area.Width, (int)area.Height, Px(8), Px(5), scale) : null);
        if (_glass == null)
        {
            var picture = await Task.Run(() => Glass.Load(wallpaper, screen, all));
            _glass = Glass.Behind(area, wallpaper, picture, screen, all, scale);
        }
        if (_glassKey == null) LayoutUpdated += (_, _) => DrawGlass(); // đảo dài ra hay ngắn lại
        _glassKey = key;
        _glassAreas.Clear();
        DrawGlass();
    }

    /// <summary>Chọn ảnh làm nền cho thanh. Ảnh được chép vào thư mục cấu hình, nên xóa hoặc dời ảnh gốc không ảnh hưởng.</summary>
    async void ChooseBackground()
    {
        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Title = T("Chọn ảnh nền cho thanh", "Choose a picture for the bar"),
            Filter = T("Ảnh", "Pictures") + "|*.jpg;*.jpeg;*.png;*.bmp;*.gif;*.webp;*.tif;*.tiff",
            InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures),
        };
        if (dialog.ShowDialog(this) != true) return;
        var copy = Path.Combine(Path.GetDirectoryName(ConfigPath)!, "background.img");
        try
        {
            if (await Task.Run(() => Glass.LoadPicture(dialog.FileName, 46)) == null) throw new IOException(T("Windows không đọc được ảnh này.", "Windows cannot read this picture."));
            var bytes = File.ReadAllBytes(dialog.FileName);
            Directory.CreateDirectory(Path.GetDirectoryName(copy)!);
            File.WriteAllBytes(copy, bytes);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { MessageBox.Show(T("Không dùng được ảnh:\n", "Cannot use this picture:\n") + e.Message, App.DisplayName); return; }
        _config.BackgroundImage = copy;
        SaveConfig();
        await UpdateGlass();
    }

    async void RemoveBackground()
    {
        _config.BackgroundImage = "";
        SaveConfig();
        await UpdateGlass();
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
