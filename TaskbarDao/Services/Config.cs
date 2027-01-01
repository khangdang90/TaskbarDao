namespace TaskbarDao.Services;

using System.IO;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;

public sealed class PinnedApp
{
    public string Name { get; set; } = "";
    public string Path { get; set; } = "";
    public string Arguments { get; set; } = "";
}

public sealed class AppGroup
{
    public string Name { get; set; } = "";
    public List<PinnedApp> Apps { get; set; } = [];
}

public sealed class Config
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    /// <summary>Kho phát hành chính thức, dùng khi config.json không ghi kho nào.</summary>
    public const string DefaultRepo = "khangdang90/TaskbarDao";

    public string Language { get; set; } = "vi"; // "vi" hoặc "en"
    public string UpdateFolder { get; set; } = ""; // thư mục chứa bản mới
    public string UpdateRepo { get; set; } = DefaultRepo; // kho GitHub, dạng "chủ/tên-kho"
    public bool ReplaceAccepted { get; set; } // bản Store: đã đồng ý cho ẩn taskbar gốc
    public bool ShowDownload { get; set; } = true;
    public bool ShowUpload { get; set; } = true;
    public bool ShowDailyDownload { get; set; } = true;
    public string BackgroundImage { get; set; } = ""; // ảnh nền của thanh; rỗng là kính lỏng
    public List<AppGroup> Groups { get; set; } = CreateDefaultGroups();

    public static Config Load(string path)
    {
        string json;
        try
        {
            json = File.ReadAllText(path, Encoding.UTF8);
        }
        catch (FileNotFoundException)
        {
            return new Config();
        }
        catch (DirectoryNotFoundException)
        {
            return new Config();
        }

        Config? config;
        try
        {
            config = JsonSerializer.Deserialize<Config>(json);
        }
        catch (JsonException)
        {
            File.Copy(path, path + ".bak", overwrite: true);
            return new Config();
        }

        if (config is null)
        {
            File.Copy(path, path + ".bak", overwrite: true);
            return new Config();
        }

        config.Language ??= "vi";
        config.UpdateFolder ??= "";
        config.BackgroundImage ??= "";
        if (string.IsNullOrWhiteSpace(config.UpdateRepo)) config.UpdateRepo = DefaultRepo; // bản 1.1.0 lưu chuỗi rỗng
        config.Groups ??= [];
        config.Groups = config.Groups.Where(group => group is not null).ToList();
        foreach (var group in config.Groups)
        {
            group.Name ??= "";
            group.Apps ??= [];
            group.Apps = group.Apps.Where(app => app is not null).ToList();
            foreach (var app in group.Apps)
            {
                app.Name ??= "";
                app.Path ??= "";
                app.Arguments ??= "";
            }
        }

        return config;
    }

    public void Save(string path)
    {
        var json = JsonSerializer.Serialize(this, SerializerOptions);
        var temporaryPath = path + ".tmp";
        File.WriteAllText(temporaryPath, json, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        File.Move(temporaryPath, path, overwrite: true);
    }

    private static List<AppGroup> CreateDefaultGroups() =>
    [
        new() { Name = "Công việc" },
        new() { Name = "Học" },
        new() { Name = "Giải trí" }
    ];
}
