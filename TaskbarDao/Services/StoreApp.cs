using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace TaskbarDao.Services;

/// <summary>Phân biệt bản Microsoft Store (gói MSIX) với bản một file exe, và chọn thư mục dữ liệu.</summary>
internal static class StoreApp
{
    const int NoPackage = 15700; // APPMODEL_ERROR_NO_PACKAGE

    public static bool IsStore { get; } = HasPackage();

    /// <summary>
    /// Bản thường: %APPDATA%\TaskbarDao. Bản Store: thư mục riêng của gói, vì Windows chuyển hướng
    /// file ghi vào %APPDATA% nên Notepad sẽ không mở được config.json ở đó.
    /// </summary>
    public static string DataFolder { get; } = Directory.CreateDirectory(Path.Combine(
        IsStore ? Windows.Storage.ApplicationData.Current.LocalFolder.Path
                : Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "TaskbarDao")).FullName;

    public static string ConfigPath { get; } = Path.Combine(DataFolder, "config.json");

    static bool HasPackage()
    {
        int length = 0;
        return GetCurrentPackageFullName(ref length, null) != NoPackage;
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    static extern int GetCurrentPackageFullName(ref int length, StringBuilder? name);
}
