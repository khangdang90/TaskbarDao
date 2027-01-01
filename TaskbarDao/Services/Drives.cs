using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace TaskbarDao.Services;

/// <summary>Một ổ đĩa. Removable là ổ cắm rời (USB, thẻ nhớ, đĩa), thoát ra được. FreeBytes và UsedPercent là null với ổ mạng, vì hỏi ổ mạng đang mất kết nối có thể chờ rất lâu.</summary>
public record DriveEntry(string Letter, string Label, long? FreeBytes, int? UsedPercent, bool Removable);

public static class Drives
{
    /// <summary>Các ổ đang dùng được. Bỏ khe thẻ nhớ và ổ đĩa quang đang trống.</summary>
    public static List<DriveEntry> Get()
    {
        var found = new List<DriveEntry>();
        foreach (var d in DriveInfo.GetDrives())
        {
            var letter = d.Name.TrimEnd('\\');
            if (d.DriveType == DriveType.Network) { found.Add(new(letter, "", null, null, false)); continue; }
            try { if (d.IsReady) found.Add(new(letter, d.VolumeLabel, d.AvailableFreeSpace, Percent(d.TotalSize, d.AvailableFreeSpace),
                d.DriveType is DriveType.Removable or DriveType.CDRom || IsUsb(letter))); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } // vừa rút ra, hoặc ổ đang khóa
        }
        return found;
    }

    /// <summary>Phần trăm đã dùng. Ổ chưa định dạng có thể báo tổng bằng 0.</summary>
    public static int? Percent(long total, long free) => total > 0 ? (int)Math.Round(100.0 * (total - free) / total) : null;

    /// <summary>Ổ cứng USB tự khai là ổ cố định (Fixed), nên phải hỏi nó nối qua cổng nào.</summary>
    static bool IsUsb(string letter)
    {
        // Quyền 0: chỉ hỏi thông tin, không cần quyền quản trị và không giữ ổ.
        using var h = CreateFile(@"\\.\" + letter, 0, 3, IntPtr.Zero, 3, 0, IntPtr.Zero);
        var query = new byte[12]; // StorageDeviceProperty, PropertyStandardQuery
        var info = new byte[1024];
        return DeviceIoControl(h, 0x2D1400, query, query.Length, info, info.Length, out _, IntPtr.Zero)
            && BitConverter.ToInt32(info, 28) == 7; // STORAGE_DEVICE_DESCRIPTOR.BusType, 7 = USB
    }

    /// <summary>Thoát ổ bằng đúng lệnh Eject của File Explorer. Phải gọi từ luồng STA. Trả về false nếu sau 10 giây ổ vẫn còn.</summary>
    public static bool Eject(string letter)
    {
        dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application")!)!;
        shell.NameSpace(17).ParseName(letter + "\\")?.InvokeVerb("eject"); // 17 = This PC
        // Lệnh chạy ngầm và không báo kết quả, nên chờ xem ổ đã nhả chưa.
        for (int i = 0; i < 50; i++)
        {
            if (!new DriveInfo(letter).IsReady) return true;
            Thread.CurrentThread.Join(200); // khác Sleep: vẫn xử lý thông điệp COM trong lúc chờ
        }
        return false;
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    static extern SafeFileHandle CreateFile(string path, uint access, uint share, IntPtr security, uint creation, uint flags, IntPtr template);
    [DllImport("kernel32.dll")]
    static extern bool DeviceIoControl(SafeFileHandle h, uint code, byte[] input, int inputSize, byte[] output, int outputSize, out int returned, IntPtr overlapped);
}
