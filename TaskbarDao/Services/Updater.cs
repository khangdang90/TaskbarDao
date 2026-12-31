using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;

namespace TaskbarDao.Services;

/// <summary>Một bản mới hơn bản đang chạy. Location là đường dẫn file hoặc link tải.</summary>
public sealed record Update(Version Version, bool FromGitHub, string Location, string Sha256);

/// <summary>Tìm bản mới trong thư mục hoặc trên GitHub Releases, lấy về và thay file exe.</summary>
public static class Updater
{
    public const string FileName = "TaskbarDao.exe";

    /// <summary>Bản mới trong thư mục, hoặc null nếu không có bản nào mới hơn.</summary>
    public static Update? CheckFolder(string folder, Version current)
    {
        var path = Path.Combine(folder, FileName);
        if (!File.Exists(path)) return null;
        var info = FileVersionInfo.GetVersionInfo(path);
        if (info.ProductName != "TaskbarDao") return null; // file khác trùng tên
        var version = new Version(info.FileMajorPart, info.FileMinorPart, info.FileBuildPart);
        return version > current ? new Update(version, false, path, HashFile(path)) : null;
    }

    /// <summary>Bản mới trên GitHub ("chủ/kho"). Lỗi mạng thì ném HttpRequestException.</summary>
    public static async Task<Update?> CheckGitHubAsync(HttpClient http, string repo, Version current)
    {
        using var response = await http.GetAsync($"https://api.github.com/repos/{repo}/releases/latest");
        if (response.StatusCode == HttpStatusCode.NotFound) return null; // chưa phát hành bản nào
        response.EnsureSuccessStatusCode();
        return ParseRelease(await response.Content.ReadAsStringAsync(), repo, current);
    }

    /// <summary>
    /// Đọc câu trả lời của GitHub. Chỉ nhận file nằm đúng trong kho đã khai báo
    /// và có mã SHA-256 để đối chiếu sau khi tải.
    /// </summary>
    public static Update? ParseRelease(string json, string repo, Version current)
    {
        using var doc = JsonDocument.Parse(json);
        var tag = doc.RootElement.GetProperty("tag_name").GetString()!.TrimStart('v', 'V');
        if (!Version.TryParse(tag, out var version) || version <= current) return null;
        foreach (var asset in doc.RootElement.GetProperty("assets").EnumerateArray())
        {
            if (asset.GetProperty("name").GetString() != FileName) continue;
            var url = asset.GetProperty("browser_download_url").GetString()!;
            var digest = asset.TryGetProperty("digest", out var d) ? d.GetString() : null;
            if (!url.StartsWith($"https://github.com/{repo}/releases/download/", StringComparison.OrdinalIgnoreCase)) return null;
            if (digest == null || !digest.StartsWith("sha256:")) return null;
            return new Update(version, true, url, digest["sha256:".Length..].ToUpperInvariant());
        }
        return null;
    }

    /// <summary>Chép hoặc tải về target, rồi đối chiếu SHA-256. Sai mã thì xóa và ném InvalidDataException.</summary>
    public static async Task FetchAsync(HttpClient http, Update update, string target, IProgress<int> progress)
    {
        try
        {
            if (update.FromGitHub)
            {
                using var response = await http.GetAsync(update.Location, HttpCompletionOption.ResponseHeadersRead);
                response.EnsureSuccessStatusCode();
                await using var source = await response.Content.ReadAsStreamAsync();
                await CopyAsync(source, response.Content.Headers.ContentLength, target, progress);
            }
            else
            {
                await using var source = File.OpenRead(update.Location);
                await CopyAsync(source, source.Length, target, progress);
            }
            if (await Task.Run(() => HashFile(target)) != update.Sha256)
                throw new InvalidDataException("SHA-256 không khớp / mismatch");
        }
        catch
        {
            File.Delete(target); // không để lại file dở dang
            throw;
        }
    }

    static async Task CopyAsync(Stream source, long? length, string target, IProgress<int> progress)
    {
        await using var output = File.Create(target);
        var buffer = new byte[1 << 20];
        long done = 0;
        int last = -1;
        for (int n; (n = await source.ReadAsync(buffer)) > 0;)
        {
            await output.WriteAsync(buffer.AsMemory(0, n));
            done += n;
            int percent = length is > 0 ? (int)(done * 100 / length.Value) : 0;
            if (percent != last) progress.Report(last = percent);
        }
    }

    /// <summary>
    /// Thay exe bằng bản mới. Windows không cho ghi đè file đang chạy nhưng cho đổi tên,
    /// nên bản cũ được giữ lại thành ".old". Hỏng giữa chừng thì trả bản cũ về chỗ cũ.
    /// </summary>
    public static void Swap(string exe, string newFile)
    {
        File.Move(exe, exe + ".old", true);
        try { File.Move(newFile, exe); }
        catch
        {
            File.Move(exe + ".old", exe);
            throw;
        }
    }

    static string HashFile(string path)
    {
        using var stream = File.OpenRead(path);
        return Convert.ToHexString(SHA256.HashData(stream));
    }
}
