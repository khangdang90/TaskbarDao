using System.IO;

namespace TaskbarDao.Services;

/// <summary>Một ổ đĩa. FreeBytes và UsedPercent là null với ổ mạng, vì hỏi ổ mạng đang mất kết nối có thể chờ rất lâu.</summary>
public record DriveEntry(string Letter, string Label, long? FreeBytes, int? UsedPercent);

public static class Drives
{
    /// <summary>Các ổ đang dùng được. Bỏ khe thẻ nhớ và ổ đĩa quang đang trống.</summary>
    public static List<DriveEntry> Get()
    {
        var found = new List<DriveEntry>();
        foreach (var d in DriveInfo.GetDrives())
        {
            var letter = d.Name.TrimEnd('\\');
            if (d.DriveType == DriveType.Network) { found.Add(new(letter, "", null, null)); continue; }
            try { if (d.IsReady) found.Add(new(letter, d.VolumeLabel, d.AvailableFreeSpace, Percent(d.TotalSize, d.AvailableFreeSpace))); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } // vừa rút ra, hoặc ổ đang khóa
        }
        return found;
    }

    /// <summary>Phần trăm đã dùng. Ổ chưa định dạng có thể báo tổng bằng 0.</summary>
    public static int? Percent(long total, long free) => total > 0 ? (int)Math.Round(100.0 * (total - free) / total) : null;
}
