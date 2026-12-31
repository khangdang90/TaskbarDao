using System.IO;
using System.Windows;
using TaskbarDao.Services;
using Xunit;

namespace TaskbarDao.Tests;

public class GlassTests
{
    static readonly Rect Screen = new(0, 0, 2496, 1664);

    static byte[] Fill(int w, int h, Func<int, int, (int R, int G, int B)> color)
    {
        var p = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                var (r, g, b) = color(x, y);
                int i = (y * w + x) * 4;
                (p[i], p[i + 1], p[i + 2], p[i + 3]) = ((byte)b, (byte)g, (byte)r, 255);
            }
        return p;
    }

    static double Lum(double r, double g, double b)
    {
        static double L(double v) => (v /= 255) <= 0.04045 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4);
        return 0.2126 * L(r) + 0.7152 * L(g) + 0.0722 * L(b);
    }

    [Theory]
    [InlineData("10", 3840, 2400, -83.2, 0, 2662.4, 1664)]   // Fill: cắt hai bên
    [InlineData("6", 3840, 2400, 0, 52, 2496, 1560)]         // Fit: chừa trên dưới
    [InlineData("2", 3840, 2400, 0, 0, 2496, 1664)]          // Stretch
    [InlineData("0", 1000, 664, 748, 500, 1000, 664)]        // Center
    public void PlacementFollowsWindowsStyle(string style, double w, double h, double x, double y, double width, double height)
    {
        var r = Wallpaper.Placement(style, new Size(w, h), Screen, Screen);
        Assert.Equal(new[] { x, y, width, height }, new[] { r.X, r.Y, r.Width, r.Height }.Select(v => Math.Round(v, 1)));
    }

    [Theory]
    [InlineData(255, 255, 255)]
    [InlineData(3, 131, 135)]
    [InlineData(255, 235, 0)]
    [InlineData(0, 0, 0)]
    public void SmallTextStaysReadableOnAnyColor(int r, int g, int b)
    {
        var glass = new Glass(Fill(300, 84, (_, _) => (r, g, b)), 300, 84, 1.5);
        var p = glass.Pixels(10, 3, 280, 69);
        int i = (34 * 280 + 140) * 4;
        double background = Lum(p[i + 2], p[i + 1], p[i]), text = Lum(0xD5, 0xDA, 0xE4);
        Assert.True((text + 0.05) / (background + 0.05) >= 4.5, $"nền {p[i + 2]},{p[i + 1]},{p[i]}");
    }

    [Fact]
    public void MixedPictureIsTintedForItsBrightestPart()
    {
        var glass = new Glass(Fill(300, 84, (x, _) => x < 200 ? (0, 0, 0) : (255, 255, 255)), 300, 84, 1.5);
        Assert.True(glass.Tint > 0.6);
    }

    [Fact]
    public void CornersAreTransparentAndCenterIsSolid()
    {
        var p = new Glass(Fill(300, 84, (_, _) => (90, 90, 90)), 300, 84, 1.5).Pixels(0, 0, 200, 69);
        Assert.Equal(0, p[3]);
        Assert.Equal(0, p[(69 * 200 - 1) * 4 + 3]);
        Assert.Equal(255, p[(34 * 200 + 100) * 4 + 3]);
    }

    [Fact]
    public void EdgeBendsPictureInwardAndCenterDoesNot()
    {
        // Nền chuyển dần từ trái sang phải: điểm lấy mẫu dời vào trong thì sáng hơn ở mép trái.
        var glass = new Glass(Fill(300, 84, (x, _) => (x / 3, x / 3, x / 3)), 300, 84, 1.5);
        var p = glass.Pixels(0, 0, 300, 69);
        double Shift(int x) => (p[(34 * 300 + x) * 4 + 1] - 28 * glass.Tint) / (1 - glass.Tint) * 3 - x;
        Assert.True(Shift(8) > 6, $"mép: {Shift(8):0.0}");
        Assert.InRange(Shift(150), -4, 4);
    }

    [Fact]
    public void DamagedPictureFallsBackToPlainColor()
    {
        var path = Path.GetTempFileName();
        try
        {
            File.WriteAllText(path, "không phải ảnh");
            Assert.Null(Glass.Load(new Wallpaper(path, default, "10", false, default), Screen, Screen));
        }
        finally { File.Delete(path); }
    }
}
