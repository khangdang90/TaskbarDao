using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

namespace TaskbarDao.Services;

/// <summary>Hình nền đang đặt trong Windows. Path rỗng nghĩa là nền một màu.</summary>
public sealed record Wallpaper(string Path, DateTime Modified, string Style, bool Tile, Color Color)
{
    public static Wallpaper Current()
    {
        const string key = @"HKEY_CURRENT_USER\Control Panel\Desktop";
        string Read(string name) => Registry.GetValue(key, name, null) as string ?? "";
        var path = Read("WallPaper");
        if (!File.Exists(path)) path = "";
        return new(path, path == "" ? default : File.GetLastWriteTimeUtc(path), Read("WallpaperStyle"), Read("TileWallpaper") == "1", SystemColors.DesktopColor);
    }

    /// <summary>Chỗ Windows đặt ảnh trên màn hình, theo kiểu Fill, Fit, Stretch, Span hoặc Center.</summary>
    public static Rect Placement(string style, Size image, Rect screen, Rect allScreens)
    {
        if (style == "2") return screen; // Stretch
        if (style == "22") screen = allScreens; // Span
        double x = screen.Width / image.Width, y = screen.Height / image.Height;
        double zoom = style switch { "10" or "22" => Math.Max(x, y), "6" => Math.Min(x, y), _ => 1 };
        double w = image.Width * zoom, h = image.Height * zoom;
        return new(screen.X + (screen.Width - w) / 2, screen.Y + (screen.Height - h) / 2, w, h);
    }
}

/// <summary>
/// Kính lỏng: bẻ cong phần hình nền nằm sau đảo như nhìn qua một thấu kính lồi có mép bo.
/// Chỉ tính lại khi hình nền hoặc kích thước đảo thay đổi, nên không tốn CPU khi đứng yên.
/// </summary>
public sealed class Glass
{
    const double MaxLuminance = 0.11; // nền tối cỡ này thì chữ sáng luôn đạt độ tương phản 4,5:1
    static readonly double[] Dark = [38, 28, 22]; // B, G, R của lớp phủ
    static readonly double[] Index = [1.54, 1.5, 1.46]; // chiết suất B, G, R; lệch nhau tạo viền cầu vồng mảnh

    readonly byte[] _sharp, _soft; // Pbgra32
    readonly int _width, _height;
    readonly double _scale;
    readonly double[]? _tints; // chỉ có ở chế độ ảnh nền: không bẻ cong, chỗ nào sáng thì phủ tối chỗ đó
    public double Tint { get; }

    public Glass(byte[] pixels, int width, int height, double scale, bool flat = false)
    {
        (_sharp, _width, _height, _scale) = (pixels, width, height, scale);
        _soft = Blur(pixels, width, height, (int)Math.Round(2.5 * scale));
        if (!flat) { Tint = TintFor(_soft); return; }
        _tints = new double[width * height];
        for (int i = 0; i < _tints.Length; i++)
            for (_tints[i] = 0.15; _tints[i] < 1 && Luminance(_soft, i * 4, _tints[i]) > MaxLuminance;) _tints[i] = Math.Min(1, _tints[i] + 0.01);
    }

    /// <summary>Đọc ảnh nền ở luồng phụ; null nếu là nền một màu hoặc ảnh hỏng.</summary>
    public static (BitmapSource Image, Size Size)? Load(Wallpaper w, Rect screen, Rect allScreens)
    {
        if (w.Path == "") return null;
        try
        {
            using var file = File.OpenRead(w.Path);
            var frame = BitmapDecoder.Create(file, BitmapCreateOptions.DelayCreation, BitmapCacheOption.None).Frames[0];
            var size = new Size(frame.PixelWidth, frame.PixelHeight);
            file.Position = 0;
            var image = new BitmapImage();
            image.BeginInit();
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.CreateOptions = BitmapCreateOptions.IgnoreColorProfile;
            image.DecodePixelWidth = (int)Math.Min(size.Width, Math.Ceiling(Wallpaper.Placement(w.Style, size, screen, allScreens).Width));
            image.StreamSource = file;
            image.EndInit();
            image.Freeze();
            return (image, size);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or NotSupportedException or FileFormatException or ArgumentException) { return null; }
    }

    /// <summary>Vẽ phần nền desktop nằm trong vùng <paramref name="area"/> (pixel thật).</summary>
    public static Glass Behind(Rect area, Wallpaper w, (BitmapSource Image, Size Size)? picture, Rect screen, Rect allScreens, double scale)
    {
        int width = (int)area.Width, height = (int)area.Height;
        var visual = new DrawingVisual();
        RenderOptions.SetBitmapScalingMode(visual, BitmapScalingMode.HighQuality);
        using (var d = visual.RenderOpen())
        {
            d.DrawRectangle(new SolidColorBrush(w.Color), null, new Rect(0, 0, width, height));
            if (picture is { } p)
            {
                d.PushTransform(new TranslateTransform(-area.X, -area.Y));
                if (w.Tile)
                    d.DrawRectangle(new ImageBrush(p.Image) { TileMode = TileMode.Tile, Stretch = Stretch.Fill, ViewportUnits = BrushMappingMode.Absolute,
                        Viewport = new Rect(screen.TopLeft, p.Size) }, null, screen);
                else d.DrawImage(p.Image, Wallpaper.Placement(w.Style, p.Size, screen, allScreens));
            }
        }
        var bitmap = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        var pixels = new byte[width * height * 4];
        bitmap.CopyPixels(pixels, width * 4, 0);
        return new(pixels, width, height, scale);
    }

    // ---------- Ảnh nền của thanh ----------

    /// <summary>Đọc ảnh, thu theo chiều cao (pixel thật), giữ tỉ lệ và chiều chụp của điện thoại; null nếu không đọc được.</summary>
    public static BitmapSource? LoadPicture(string path, int height)
    {
        try
        {
            using var file = File.OpenRead(path);
            var metadata = BitmapDecoder.Create(file, BitmapCreateOptions.DelayCreation, BitmapCacheOption.None).Frames[0].Metadata as BitmapMetadata;
            ushort turn = 1;
            try { if (metadata?.GetQuery("System.Photo.Orientation") is ushort o) turn = o; } catch (NotSupportedException) { } // loại ảnh không ghi chiều chụp
            file.Position = 0;
            var image = new BitmapImage();
            image.BeginInit();
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.CreateOptions = BitmapCreateOptions.IgnoreColorProfile;
            image.Rotation = turn switch { 3 => Rotation.Rotate180, 6 => Rotation.Rotate90, 8 => Rotation.Rotate270, _ => Rotation.Rotate0 };
            if (turn is 6 or 8) image.DecodePixelWidth = height; else image.DecodePixelHeight = height; // xoay ngang thì chiều rộng thành chiều cao
            image.StreamSource = file;
            image.EndInit();
            var pixels = new FormatConvertedBitmap(image, PixelFormats.Pbgra32, null, 0);
            pixels.Freeze();
            return pixels;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or NotSupportedException or FileFormatException or ArgumentException
            or OverflowException or System.Runtime.InteropServices.COMException) { return null; }
    }

    /// <summary>
    /// Đặt ảnh sát trái, không kéo dãn. Mép phải của ảnh tan dần vào màu của chính mép đó, rồi chuyển dần sang màu trung bình của cả ảnh.
    /// </summary>
    /// <param name="left">Chỗ ảnh bắt đầu, tức mép trái của đảo trái.</param>
    /// <param name="top">Mép trên của các đảo.</param>
    public static Glass FromPicture(BitmapSource picture, int width, int height, int left, int top, double scale)
    {
        int w = picture.PixelWidth, h = picture.PixelHeight;
        var source = new byte[w * h * 4];
        picture.CopyPixels(source, w * 4, 0);
        for (int i = 0; i < source.Length; i += 4) // ảnh PNG trong suốt thì lót màu tối
            for (int c = 0; c < 3; c++) source[i + c] = (byte)(source[i + c] + Dark[c] * (255 - source[i + 3]) / 255);

        int edgeStart = w - Math.Max(1, w / 8);
        var edge = new double[h * 3]; // màu trung bình của mép phải, theo từng hàng
        var average = new double[3];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                for (int c = 0; c < 3; c++)
                {
                    double v = source[(y * w + x) * 4 + c];
                    average[c] += v / (w * h);
                    if (x >= edgeStart) edge[y * 3 + c] += v / (w - edgeStart);
                }
        int reach = Math.Max(1, h / 4); // làm mượt theo chiều dọc để phần đổ màu không thành sọc
        var smooth = new double[h * 3];
        for (int y = 0; y < h; y++)
            for (int c = 0; c < 3; c++)
                for (int k = -reach; k <= reach; k++) smooth[y * 3 + c] += edge[Math.Clamp(y + k, 0, h - 1) * 3 + c] / (2 * reach + 1);

        static double Ease(double t) => (t = Math.Clamp(t, 0, 1)) * t * (3 - 2 * t);
        var pixels = new byte[width * height * 4];
        for (int y = 0; y < height; y++)
        {
            int sy = Math.Clamp(y - top, 0, h - 1);
            for (int x = 0; x < width; x++)
            {
                int sx = Math.Max(0, x - left), i = (y * width + x) * 4;
                double melt = Ease((sx - w * 0.65) / (w * 0.35)), far = Ease((double)(sx - w) / (width * 0.6));
                for (int c = 0; c < 3; c++)
                {
                    double fill = smooth[sy * 3 + c] + (average[c] - smooth[sy * 3 + c]) * far;
                    double v = sx < w ? source[(sy * w + sx) * 4 + c] : fill;
                    pixels[i + c] = (byte)Math.Round(v + (fill - v) * melt);
                }
                pixels[i + 3] = 255;
            }
        }
        return new(pixels, width, height, scale, flat: true);
    }

    /// <summary>Tấm kính cho một đảo nằm ở (left, top) trong vùng nền.</summary>
    public BitmapSource Render(int left, int top, int width, int height)
    {
        var image = BitmapSource.Create(width, height, 96 * _scale, 96 * _scale, PixelFormats.Pbgra32, null, Pixels(left, top, width, height), width * 4);
        image.Freeze();
        return image;
    }

    /// <summary>Độ bo góc của đảo, theo đơn vị WPF. Đảo cao 46, nên 23 là tròn hẳn hai đầu.</summary>
    const double Corner = 10;

    public byte[] Pixels(int left, int top, int width, int height)
    {
        var result = new byte[width * height * 4];
        double halfW = width / 2.0, halfH = height / 2.0, half = Math.Min(halfW, halfH), radius = Math.Min(Corner * _scale, half);
        double bezel = half * 0.85, thick = 20 * _scale, gap = 5 * _scale, rimWidth = 1.5 * _scale;
        Span<double> color = stackalloc double[3];
        for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                double px = x + 0.5 - halfW, py = y + 0.5 - halfH;
                // Khoảng cách tới mép và hướng vuông góc với mép.
                double qx = Math.Abs(px) - halfW + radius, qy = Math.Abs(py) - halfH + radius;
                double depth = radius - (qx > 0 && qy > 0 ? Math.Sqrt(qx * qx + qy * qy) : Math.Max(qx, qy));
                // Hướng đổi dần trên cả nửa chiều cao, để hình bẻ cong ở góc không bị gãy nếp.
                double hx = Math.Max(0, Math.Abs(px) - halfW + half), hy = Math.Max(0, Math.Abs(py) - halfH + half), h = Math.Sqrt(hx * hx + hy * hy);
                double nx = h > 0 ? hx / h : 0, ny = h > 0 ? hy / h : 1;
                double cover = Math.Clamp(depth + 0.5, 0, 1);
                if (cover == 0) continue;
                nx *= Math.Sign(px); ny *= Math.Sign(py);

                // Mặt kính cong ở mép, phẳng ở giữa; tia sáng gãy theo định luật Snell.
                double t = Math.Clamp(depth / bezel, 0.02, 1), u = 1 - t, u4 = u * u * u * u;
                double rise = Math.Pow(1 - u4, 0.25), angle = Math.Atan(u * u * u / Math.Pow(1 - u4, 0.75) * thick / bezel);
                for (int c = 0; c < 3; c++)
                {
                    if (_tints != null)
                    {
                        int at = Math.Clamp(top + y, 0, _height - 1) * _width + Math.Clamp(left + x, 0, _width - 1);
                        color[c] = _sharp[at * 4 + c] + (Dark[c] - _sharp[at * 4 + c]) * _tints[at];
                        continue;
                    }
                    double shift = (rise * thick + gap) * Math.Tan(angle - Math.Asin(Math.Sin(angle) / Index[c]));
                    double sx = left + x - nx * shift, sy = top + y - ny * shift;
                    double value = Sample(_sharp, sx, sy, c) * (1 - t) + Sample(_soft, sx, sy, c) * t; // mép rõ, giữa mờ cho dễ đọc
                    color[c] = value + (Dark[c] - value) * Tint;
                }

                // Viền sáng: nguồn sáng ở trên bên trái, phản chiếu yếu hơn ở góc đối diện.
                double facing = -(nx * 0.5 + ny * 0.866), shine = facing > 0 ? facing * facing : facing * facing * 0.45;
                double rim = Math.Clamp(1 - depth / rimWidth, 0, 1) * (0.2 + 0.65 * shine) + 0.1 * u * u * Math.Max(0, facing);
                int i = (y * width + x) * 4;
                for (int c = 0; c < 3; c++) result[i + c] = (byte)Math.Round((color[c] + (255 - color[c]) * rim) * cover);
                result[i + 3] = (byte)Math.Round(255 * cover);
            }
        return result;
    }

    double Sample(byte[] source, double x, double y, int channel)
    {
        x = Math.Clamp(x, 0, _width - 1); y = Math.Clamp(y, 0, _height - 1);
        int x0 = (int)x, y0 = (int)y, x1 = Math.Min(x0 + 1, _width - 1), y1 = Math.Min(y0 + 1, _height - 1);
        double fx = x - x0, fy = y - y0;
        double At(int a, int b) => source[(b * _width + a) * 4 + channel];
        return (At(x0, y0) * (1 - fx) + At(x1, y0) * fx) * (1 - fy) + (At(x0, y1) * (1 - fx) + At(x1, y1) * fx) * fy;
    }

    /// <summary>Hình nền càng sáng thì lớp phủ tối càng dày, để chữ luôn đọc được.</summary>
    static double TintFor(byte[] pixels)
    {
        double tint = 0.15;
        for (int i = 0; i < pixels.Length; i += 4 * 7) // lấy mẫu 1/7 số điểm là đủ
            while (tint < 1 && Luminance(pixels, i, tint) > MaxLuminance) tint += 0.01;
        return Math.Min(tint, 1);
    }

    static readonly double[] Linear = [.. Enumerable.Range(0, 256).Select(v => v / 255.0).Select(v => v <= 0.04045 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4))];

    static double Luminance(byte[] p, int i, double tint)
    {
        double L(int c) => Linear[(int)(p[i + c] + (Dark[c] - p[i + c]) * tint)];
        return 0.0722 * L(0) + 0.7152 * L(1) + 0.2126 * L(2);
    }

    /// <summary>Làm mờ hai lượt bằng trung bình trượt, gần giống Gauss.</summary>
    static byte[] Blur(byte[] source, int width, int height, int radius)
    {
        var current = source;
        for (int pass = 0; pass < 2; pass++)
        {
            current = Line(current, width, height, 4, width * 4);
            current = Line(current, height, width, width * 4, 4);
        }
        return current;

        byte[] Line(byte[] from, int length, int lines, int step, int next)
        {
            var to = new byte[from.Length];
            for (int line = 0; line < lines; line++)
                for (int c = 0; c < 4; c++)
                {
                    int start = line * next + c, sum = 0, count = radius * 2 + 1;
                    int At(int k) => from[start + Math.Clamp(k, 0, length - 1) * step];
                    for (int k = -radius; k <= radius; k++) sum += At(k);
                    for (int k = 0; k < length; k++) { to[start + k * step] = (byte)((sum + count / 2) / count); sum += At(k + radius + 1) - At(k - radius); }
                }
            return to;
        }
    }
}
