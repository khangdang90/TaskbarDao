using System.IO;

namespace TaskbarDao.Services;

public sealed record Junk(List<FileInfo> Temp, List<FileInfo> Cache)
{
    public static long Size(List<FileInfo> files) => files.Sum(f => f.Length);
    public long TotalBytes => Size(Temp) + Size(Cache);
    public int Count => Temp.Count + Cache.Count;
}

/// <summary>Dọn %TEMP% và cache của Windows (ảnh thu nhỏ, icon, DirectX). Không đụng tới trình duyệt.</summary>
public static class Cleaner
{
    // File mới hơn mức này có thể đang được bộ cài hoặc app khác dùng dở.
    static readonly TimeSpan MinAge = TimeSpan.FromHours(24);

    public static Junk ScanWindows()
    {
        var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var temp = new DirectoryInfo(Path.TrimEndingDirectorySeparator(Path.GetTempPath()));
        // Chốt an toàn: biến TEMP bị đặt sai (ví dụ trỏ vào ổ đĩa) thì không dọn.
        bool safe = temp.Name.Equals("Temp", StringComparison.OrdinalIgnoreCase) || temp.Name.Equals("Tmp", StringComparison.OrdinalIgnoreCase);
        var explorer = Path.Combine(local, @"Microsoft\Windows\Explorer");
        return new Junk(
            safe ? Scan(temp.FullName, "*", DateTime.UtcNow, Path.Combine(temp.FullName, ".net")) : [],
            [
                .. Scan(explorer, "thumbcache_*.db", DateTime.UtcNow),
                .. Scan(explorer, "iconcache_*.db", DateTime.UtcNow),
                .. Scan(Path.Combine(local, "D3DSCache"), "*", DateTime.UtcNow),
            ]);
    }

    /// <summary>Tìm file cũ hơn 24 giờ. Không đi vào thư mục liên kết (junction, symlink).</summary>
    /// <param name="exclude">Thư mục bỏ qua. %TEMP%\.net là nơi app .NET kiểu một file (gồm chính app này) để file đang dùng.</param>
    public static List<FileInfo> Scan(string root, string pattern, DateTime utcNow, string? exclude = null)
    {
        var dir = new DirectoryInfo(root);
        if (!dir.Exists || dir.Attributes.HasFlag(FileAttributes.ReparsePoint)) return [];
        var options = new EnumerationOptions
        {
            RecurseSubdirectories = true,
            IgnoreInaccessible = true,
            AttributesToSkip = FileAttributes.ReparsePoint,
        };
        return dir.EnumerateFiles(pattern, options)
            .Where(f => exclude == null || !f.FullName.StartsWith(exclude + @"\", StringComparison.OrdinalIgnoreCase))
            .Where(f => utcNow - f.LastWriteTimeUtc > MinAge && utcNow - f.CreationTimeUtc > MinAge)
            .ToList();
    }

    /// <summary>Xóa hẳn. File đang được dùng hoặc không có quyền thì bỏ qua.</summary>
    public static (long Freed, int Skipped) Delete(IEnumerable<FileInfo> files, string root)
    {
        long freed = 0;
        int skipped = 0;
        var folders = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var f in files)
        {
            long size = f.Length;
            try { f.Delete(); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { skipped++; continue; }
            freed += size;
            folders.Add(f.DirectoryName!);
        }
        // Thư mục vừa bị dọn trống thì xóa luôn, từ trong ra ngoài, dừng ở thư mục gốc.
        foreach (var folder in folders.OrderByDescending(x => x.Length))
            for (var d = folder; d.Length > root.Length && d.StartsWith(root, StringComparison.OrdinalIgnoreCase); d = Path.GetDirectoryName(d)!)
            {
                try { Directory.Delete(d); } // chỉ xóa được khi trống
                catch (Exception e) when (e is IOException or UnauthorizedAccessException) { break; }
            }
        return (freed, skipped);
    }

    public static (long Freed, int Skipped) Delete(Junk junk)
    {
        var a = Delete(junk.Temp, Path.TrimEndingDirectorySeparator(Path.GetTempPath()));
        var b = Delete(junk.Cache, Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData) + @"\D3DSCache");
        return (a.Freed + b.Freed, a.Skipped + b.Skipped);
    }
}
