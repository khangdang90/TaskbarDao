using System.IO;
using System.Text.Json;

namespace TaskbarDao.Services;

/// <summary>
/// Tổng download trong ngày, theo ngày của máy tính. Chỉ cộng phần tải lúc app đang chạy.
/// </summary>
public sealed class DailyTraffic
{
    sealed record Saved(DateOnly Date, long Bytes);

    readonly string _path;
    DateOnly _date;

    public long Bytes { get; private set; }

    public DailyTraffic(string path, DateOnly today)
    {
        _path = path;
        _date = today;
        if (!File.Exists(path)) return;
        try
        {
            var saved = JsonSerializer.Deserialize<Saved>(File.ReadAllText(path));
            if (saved?.Date == today && saved.Bytes > 0) Bytes = saved.Bytes;
        }
        catch (JsonException) { } // file hỏng: đếm lại từ 0
    }

    public void Add(long bytes, DateOnly today)
    {
        if (today != _date) { _date = today; Bytes = 0; } // sang ngày mới
        Bytes += bytes;
    }

    public void Save()
    {
        // Ghi ra file tạm rồi đổi tên, để mất điện giữa chừng không làm hỏng số cũ.
        try
        {
            File.WriteAllText(_path + ".tmp", JsonSerializer.Serialize(new Saved(_date, Bytes)));
            File.Move(_path + ".tmp", _path, true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } // file đang bị app khác giữ: lần sau ghi lại
    }

    public static string Format(long bytes)
    {
        double mb = bytes / 1048576.0;
        var c = System.Globalization.CultureInfo.InvariantCulture;
        return mb < 1024 ? mb.ToString("0", c) + " MB" : (mb / 1024).ToString("0.00", c) + " GB";
    }
}
