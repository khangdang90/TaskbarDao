using System.Windows.Media;
using System.Windows.Media.Imaging;
using TaskbarDao.Services;
using Xunit;

namespace TaskbarDao.Tests;

public class WindowListTests
{
    static BitmapSource Image(byte alpha)
    {
        var px = new byte[8 * 8 * 4];
        px[4 * 20 + 3] = alpha; // chỉ một điểm ảnh
        return BitmapSource.Create(8, 8, 96, 96, PixelFormats.Bgra32, null, px, 8 * 4);
    }

    [Fact] public void Fully_transparent_icon_is_blank() => Assert.True(WindowList.IsBlank(Image(0)));
    [Fact] public void One_visible_pixel_is_not_blank() => Assert.False(WindowList.IsBlank(Image(1)));
    [Fact] public void Missing_app_has_no_name() => Assert.Null(WindowList.GetName(@"shell:AppsFolder\Chrome._crx_khongco"));
    [Theory]
    [InlineData("Chrome._crx_hacccediengokmlnmoeejljblm", true)]
    [InlineData("FACEBOOK.FACEBOOK_8xx8rvfyw5nnt!App", true)]
    [InlineData("MSEdge", false)] // cửa sổ trình duyệt thường
    [InlineData("Chrome", false)]
    public void Web_app_is_told_apart_from_its_browser(string id, bool webApp) => Assert.Equal(webApp, WindowList.IsWebAppId(id));

    [Fact] public void Existing_file_has_a_name() => Assert.False(string.IsNullOrEmpty(WindowList.GetName(Environment.ProcessPath!)));
}
