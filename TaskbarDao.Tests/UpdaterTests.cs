using System.IO;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using TaskbarDao.Services;
using Xunit;

namespace TaskbarDao.Tests;

public sealed class UpdaterTests : IDisposable
{
    // Mỗi test dùng thư mục tạm riêng để không ảnh hưởng test khác.
    private readonly string tempFolder;

    // Lấy từ chính app để tăng phiên bản không làm hỏng test.
    private static readonly Version AppVersion = new(typeof(Updater).Assembly.GetName().Version!.ToString(3));

    public UpdaterTests()
    {
        tempFolder = Path.Combine(Path.GetTempPath(), "TaskbarDao.Tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempFolder);
    }

    public void Dispose()
    {
        if (Directory.Exists(tempFolder))
            Directory.Delete(tempFolder, true);
    }

    [Fact]
    public void CheckFolder_Newer_ReturnsVersionAndLocalLocation()
    {
        string exe = CopyRealExecutable();

        Update? update = Updater.CheckFolder(tempFolder, new Version(1, 0, 0));

        Assert.NotNull(update);
        Assert.Equal(AppVersion, update.Version);
        Assert.False(update.FromGitHub);
        Assert.Equal(exe, update.Location);
    }

    [Fact]
    public void CheckFolder_CurrentOrNewerVersion_ReturnsNull()
    {
        CopyRealExecutable();

        Assert.Null(Updater.CheckFolder(tempFolder, AppVersion));
        Assert.Null(Updater.CheckFolder(tempFolder, new Version(AppVersion.Major + 1, 0, 0)));
    }

    [Fact]
    public void CheckFolder_MissingFileMissingFolderOrTextFile_ReturnsNull()
    {
        Assert.Null(Updater.CheckFolder(tempFolder, new Version(1, 0, 0)));

        string missingFolder = Path.Combine(tempFolder, "missing");
        Assert.Null(Updater.CheckFolder(missingFolder, new Version(1, 0, 0)));

        File.WriteAllText(Path.Combine(tempFolder, Updater.FileName), "khong phai exe");
        Assert.Null(Updater.CheckFolder(tempFolder, new Version(1, 0, 0)));
    }

    [Fact]
    public void ParseRelease_ValidNewerRelease_ReturnsVersionUrlAndUppercaseHash()
    {
        const string json = """
            {
              "tag_name": "v1.2.0",
              "assets": [{
                "name": "TaskbarDao.exe",
                "browser_download_url": "https://github.com/owner/repo/releases/download/v1.2.0/TaskbarDao.exe",
                "digest": "sha256:abcdef"
              }]
            }
            """;

        Update? update = Updater.ParseRelease(json, "owner/repo", new Version(1, 1, 0));

        Assert.NotNull(update);
        Assert.Equal(new Version(1, 2, 0), update.Version);
        Assert.True(update.FromGitHub);
        Assert.Equal("https://github.com/owner/repo/releases/download/v1.2.0/TaskbarDao.exe", update.Location);
        Assert.Equal("ABCDEF", update.Sha256);
    }

    [Fact]
    public void ParseRelease_SameOrOlderVersionAndInvalidTag_ReturnNull()
    {
        string same = ReleaseJson("v1.1.0", "owner/repo", "sha256:abcdef");
        string older = ReleaseJson("v1.0.0", "owner/repo", "sha256:abcdef");
        string invalidTag = """
            {"tag_name":"latest","assets":[{"name":"TaskbarDao.exe","browser_download_url":"https://github.com/owner/repo/releases/download/latest/TaskbarDao.exe","digest":"sha256:abcdef"}]}
            """;

        Assert.Null(Updater.ParseRelease(same, "owner/repo", new Version(1, 1, 0)));
        Assert.Null(Updater.ParseRelease(older, "owner/repo", new Version(1, 1, 0)));
        Assert.Null(Updater.ParseRelease(invalidTag, "owner/repo", new Version(1, 1, 0)));
    }

    [Fact]
    public void ParseRelease_TagWithoutV_Works()
    {
        string json = ReleaseJson("1.2.0", "owner/repo", "sha256:abcdef");

        Update? update = Updater.ParseRelease(json, "owner/repo", new Version(1, 1, 0));

        Assert.NotNull(update);
        Assert.Equal(new Version(1, 2, 0), update.Version);
    }

    [Fact]
    public void ParseRelease_MissingOrNullDigestAndWrongRepoOrAsset_ReturnNull()
    {
        const string missingDigest = """
            {"tag_name":"v1.2.0","assets":[{"name":"TaskbarDao.exe","browser_download_url":"https://github.com/owner/repo/releases/download/v1.2.0/TaskbarDao.exe"}]}
            """;
        const string nullDigest = """
            {"tag_name":"v1.2.0","assets":[{"name":"TaskbarDao.exe","browser_download_url":"https://github.com/owner/repo/releases/download/v1.2.0/TaskbarDao.exe","digest":null}]}
            """;
        const string wrongRepo = """
            {"tag_name":"v1.2.0","assets":[{"name":"TaskbarDao.exe","browser_download_url":"https://github.com/other/repo/releases/download/v1.2.0/TaskbarDao.exe","digest":"sha256:abcdef"}]}
            """;
        const string wrongAsset = """
            {"tag_name":"v1.2.0","assets":[{"name":"README.txt","browser_download_url":"https://github.com/owner/repo/releases/download/v1.2.0/README.txt","digest":"sha256:abcdef"}]}
            """;

        Assert.Null(Updater.ParseRelease(missingDigest, "owner/repo", new Version(1, 1, 0)));
        Assert.Null(Updater.ParseRelease(nullDigest, "owner/repo", new Version(1, 1, 0)));
        Assert.Null(Updater.ParseRelease(wrongRepo, "owner/repo", new Version(1, 1, 0)));
        Assert.Null(Updater.ParseRelease(wrongAsset, "owner/repo", new Version(1, 1, 0)));
    }

    [Fact]
    public async Task CheckGitHubAsync_404_ReturnsNull()
    {
        using var http = new HttpClient(new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.NotFound)));

        Update? update = await Updater.CheckGitHubAsync(http, "owner/repo", new Version(1, 1, 0));

        Assert.Null(update);
    }

    [Fact]
    public async Task CheckGitHubAsync_500_ThrowsHttpRequestException()
    {
        using var http = new HttpClient(new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.InternalServerError)));

        await Assert.ThrowsAsync<HttpRequestException>(
            () => Updater.CheckGitHubAsync(http, "owner/repo", new Version(1, 1, 0)));
    }

    [Fact]
    public async Task FetchAsync_FolderCopyRightHash_CreatesIdenticalFileAndReports100()
    {
        string source = Path.Combine(tempFolder, "source.bin");
        byte[] content = Encoding.UTF8.GetBytes("noi dung cap nhat");
        await File.WriteAllBytesAsync(source, content);
        string target = Path.Combine(tempFolder, "target.exe");
        var update = new Update(new Version(1, 2, 0), false, source, HashBytes(content));
        var progress = new SyncProgress();
        using var http = new HttpClient(new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)));

        await Updater.FetchAsync(http, update, target, progress);

        Assert.Equal(content, await File.ReadAllBytesAsync(target));
        Assert.Equal(100, progress.Last);
    }

    [Fact]
    public async Task FetchAsync_WrongHash_ThrowsAndTargetDoesNotExist()
    {
        string source = Path.Combine(tempFolder, "source.bin");
        await File.WriteAllTextAsync(source, "du lieu sai ma");
        string target = Path.Combine(tempFolder, "target.exe");
        var update = new Update(new Version(1, 2, 0), false, source, "000000");
        using var http = new HttpClient(new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)));

        await Assert.ThrowsAsync<InvalidDataException>(
            () => Updater.FetchAsync(http, update, target, new SyncProgress()));
        Assert.False(File.Exists(target));
    }

    [Fact]
    public async Task FetchAsync_GitHubDownloadThroughStub_Works()
    {
        byte[] content = Encoding.UTF8.GetBytes("tai qua stub");
        string target = Path.Combine(tempFolder, "download.exe");
        var update = new Update(
            new Version(1, 2, 0),
            true,
            "https://github.com/owner/repo/releases/download/v1.2.0/TaskbarDao.exe",
            HashBytes(content));
        var progress = new SyncProgress();
        using var http = new HttpClient(new StubHandler(_ =>
        {
            var response = new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new ByteArrayContent(content)
            };
            return response;
        }));

        await Updater.FetchAsync(http, update, target, progress);

        Assert.Equal(content, await File.ReadAllBytesAsync(target));
        Assert.Equal(100, progress.Last);
    }

    [Fact]
    public void Swap_NewFileReplacesExeAndOverwritesOldBackup()
    {
        string exe = Path.Combine(tempFolder, "TaskbarDao.exe");
        string newFile = Path.Combine(tempFolder, "new.exe");
        string oldFile = exe + ".old";
        File.WriteAllText(exe, "noi dung cu");
        File.WriteAllText(oldFile, "backup cu");
        File.WriteAllText(newFile, "noi dung moi");

        Updater.Swap(exe, newFile);

        Assert.Equal("noi dung moi", File.ReadAllText(exe));
        Assert.Equal("noi dung cu", File.ReadAllText(oldFile));
        Assert.False(File.Exists(newFile));
    }

    [Fact]
    public void Swap_MissingNewFile_RestoresOldExe()
    {
        string exe = Path.Combine(tempFolder, "TaskbarDao.exe");
        string missingNewFile = Path.Combine(tempFolder, "missing.exe");
        File.WriteAllText(exe, "noi dung cu");

        Assert.Throws<FileNotFoundException>(() => Updater.Swap(exe, missingNewFile));
        Assert.Equal("noi dung cu", File.ReadAllText(exe));
    }

    private string CopyRealExecutable()
    {
        // Bản DLL runtime có metadata thực để kiểm tra CheckFolder.
        string source = Path.Combine(AppContext.BaseDirectory, "TaskbarDao.dll");
        string destination = Path.Combine(tempFolder, Updater.FileName);
        File.Copy(source, destination, true);
        return destination;
    }

    private static string ReleaseJson(string tag, string repo, string digest)
    {
        return $$"""
            {"tag_name":"{{tag}}","assets":[{"name":"TaskbarDao.exe","browser_download_url":"https://github.com/{{repo}}/releases/download/{{tag}}/TaskbarDao.exe","digest":"{{digest}}"}]}
            """;
    }

    private static string HashBytes(byte[] bytes)
    {
        return Convert.ToHexString(SHA256.HashData(bytes));
    }

    private sealed class SyncProgress : IProgress<int>
    {
        public int Last { get; private set; } = -1;

        public void Report(int value)
        {
            Last = value;
        }
    }

    private sealed class StubHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, HttpResponseMessage> responder;

        public StubHandler(Func<HttpRequestMessage, HttpResponseMessage> responder)
        {
            this.responder = responder;
        }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            return Task.FromResult(responder(request));
        }
    }
}
