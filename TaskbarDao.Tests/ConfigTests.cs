namespace TaskbarDao.Tests;

using System.IO;
using System.Text;
using TaskbarDao.Services;
using Xunit;

public sealed class ConfigTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
    private string ConfigPath => Path.Combine(_directory, "config.json");

    public ConfigTests()
    {
        Directory.CreateDirectory(_directory);
    }

    [Fact]
    public void MissingFileReturnsDefaultsWithoutCreatingFile()
    {
        var config = Config.Load(ConfigPath);

        Assert.False(File.Exists(ConfigPath));
        Assert.Equal(420, config.ShipOffsetMinutes);
        Assert.Equal(new[] { "Công việc", "Học", "Giải trí" }, config.Groups.Select(group => group.Name));
        Assert.All(config.Groups, group => Assert.Empty(group.Apps));
    }

    [Fact]
    public void LoadUsesExactlyTheGroupsInTheFile()
    {
        File.WriteAllText(ConfigPath, """{"Groups":[{"Name":"Custom","Apps":[]}]}""");

        var config = Config.Load(ConfigPath);

        Assert.Single(config.Groups);
        Assert.Equal("Custom", config.Groups[0].Name);
    }

    [Fact]
    public void LoadNormalizesNullListsItemsAndStrings()
    {
        File.WriteAllText(
            ConfigPath,
            """{"Groups":[null,{"Name":null,"Apps":null},{"Name":"Apps","Apps":[null,{"Name":null,"Path":null,"Arguments":null}]}]}""");

        var config = Config.Load(ConfigPath);

        Assert.Equal(2, config.Groups.Count);
        Assert.Equal("", config.Groups[0].Name);
        Assert.Empty(config.Groups[0].Apps);
        Assert.Single(config.Groups[1].Apps);
        Assert.Equal("", config.Groups[1].Apps[0].Name);
        Assert.Equal("", config.Groups[1].Apps[0].Path);
        Assert.Equal("", config.Groups[1].Apps[0].Arguments);
    }

    [Fact]
    public void NullGroupsBecomeEmpty()
    {
        File.WriteAllText(ConfigPath, """{"Groups":null}""");

        Assert.Empty(Config.Load(ConfigPath).Groups);
    }

    [Fact]
    public void MissingGroupsPropertyKeepsDefaults()
    {
        File.WriteAllText(ConfigPath, """{"ShipOffsetMinutes":123}""");

        var config = Config.Load(ConfigPath);

        Assert.Equal(123, config.ShipOffsetMinutes);
        Assert.Equal(3, config.Groups.Count);
    }

    [Theory]
    [InlineData("{")]
    [InlineData("null")]
    public void InvalidJsonAndJsonNullAreBackedUp(string json)
    {
        File.WriteAllText(ConfigPath, json);
        File.WriteAllText(ConfigPath + ".bak", "old backup");

        var config = Config.Load(ConfigPath);

        Assert.Equal(json, File.ReadAllText(ConfigPath + ".bak"));
        Assert.Equal(3, config.Groups.Count);
    }

    [Fact]
    public void LockedFileErrorsPropagate()
    {
        File.WriteAllText(ConfigPath, "{}");
        using var locked = new FileStream(ConfigPath, FileMode.Open, FileAccess.ReadWrite, FileShare.None);

        Assert.Throws<IOException>(() => Config.Load(ConfigPath));
    }

    [Fact]
    public void SaveWritesIndentedUtf8WithoutBomAndOverwritesAtomically()
    {
        var config = new Config();
        config.Groups = [new AppGroup { Name = "Công việc" }];
        File.WriteAllText(ConfigPath, "old content");

        config.Save(ConfigPath);

        var bytes = File.ReadAllBytes(ConfigPath);
        Assert.False(bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF);
        var json = Encoding.UTF8.GetString(bytes);
        Assert.Contains("Công việc", json);
        Assert.Contains(Environment.NewLine, json);
        Assert.DoesNotContain("\\u", json, StringComparison.OrdinalIgnoreCase);
        Assert.False(File.Exists(ConfigPath + ".tmp"));
        Assert.Single(Config.Load(ConfigPath).Groups);
    }

    public void Dispose()
    {
        Directory.Delete(_directory, recursive: true);
    }
}
