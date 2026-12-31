using System.ComponentModel;
using System.IO;
using System.Net.Http;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using TaskbarDao.Services;

namespace TaskbarDao;

/// <summary>Phần cập nhật: tìm bản mới, hỏi người dùng, thay file và mở lại.</summary>
public partial class BarWindow
{
    static readonly HttpClient Http = CreateHttp();

    static HttpClient CreateHttp()
    {
        var http = new HttpClient();
        http.DefaultRequestHeaders.UserAgent.ParseAdd("TaskbarDao"); // GitHub bắt buộc có tên app
        return http;
    }

    async void Update_Click(object s, RoutedEventArgs e)
    {
        SetUpdateBusy(true);
        var current = GetType().Assembly.GetName().Version!;
        current = new Version(current.Major, current.Minor, current.Build);
        Update? update = null;
        string? problem = null;
        try
        {
            // Thư mục trước, không có bản mới thì hỏi GitHub.
            if (_config.UpdateFolder.Length > 0)
                update = await Task.Run(() => Updater.CheckFolder(_config.UpdateFolder, current));
            if (update == null && _config.UpdateRepo.Length > 0)
                update = await Updater.CheckGitHubAsync(Http, _config.UpdateRepo, current);
        }
        catch (Exception x) when (x is HttpRequestException or TaskCanceledException)
        {
            problem = T("Không kết nối được GitHub", "Cannot reach GitHub");
        }
        catch (Exception x) when (x is JsonException or KeyNotFoundException or IOException or UnauthorizedAccessException)
        {
            problem = T("Không đọc được bản mới: ", "Cannot read the update: ") + x.Message;
        }
        SetUpdateBusy(false);

        MenuItem Info(string text) => new() { Header = text.Replace("_", "__"), IsEnabled = false };
        var items = new List<object> { Info(T("Đang dùng bản ", "Current version ") + current) };
        if (update != null)
        {
            items.Add(Info(T("Có bản mới ", "New version ") + update.Version + (update.FromGitHub ? " · GitHub" : T(" · thư mục", " · folder"))));
            items.Add(Entry(T("Cập nhật và mở lại", "Update and restart"), () => InstallUpdate(update)));
        }
        else if (_config.UpdateFolder.Length == 0 && _config.UpdateRepo.Length == 0)
            items.Add(Info(T("Chưa chọn nơi lấy bản mới", "No update source chosen yet")));
        else
            items.Add(Info(problem ?? T("Không có bản nào mới hơn", "No newer version found")));
        items.Add(new Separator());
        if (_config.UpdateFolder.Length > 0) items.Add(Info(T("Thư mục: ", "Folder: ") + _config.UpdateFolder));
        if (_config.UpdateRepo.Length > 0) items.Add(Info("GitHub: " + _config.UpdateRepo));
        items.Add(Entry(T("Chọn thư mục cập nhật...", "Choose update folder..."), ChooseUpdateFolder));
        OpenMenu(UpdateButton, [.. items]);
    }

    void ChooseUpdateFolder()
    {
        var dialog = new Microsoft.Win32.OpenFolderDialog { Title = T("Chọn thư mục chứa bản TaskbarDao mới", "Choose the folder with new TaskbarDao versions") };
        if (dialog.ShowDialog() != true) return;
        _config.UpdateFolder = dialog.FolderName;
        SaveConfig();
    }

    async void InstallUpdate(Update update)
    {
        SetUpdateBusy(true);
        UpdateProgress.Visibility = Visibility.Visible;
        var exe = Environment.ProcessPath!;
        try
        {
            await Updater.FetchAsync(Http, update, exe + ".new", new Progress<int>(p => UpdateProgress.Text = p + "%"));
            Updater.Swap(exe, exe + ".new");
            try { ((App)Application.Current).StartUpdated(); }
            catch (Win32Exception)
            {
                File.Move(exe + ".old", exe, true); // bản mới không mở được: trả bản cũ về
                throw;
            }
            Close();
        }
        catch (Exception x) when (x is IOException or InvalidDataException or UnauthorizedAccessException or HttpRequestException or Win32Exception)
        {
            UpdateProgress.Visibility = Visibility.Collapsed;
            SetUpdateBusy(false);
            MessageBox.Show(T("Chưa cập nhật được, bản đang dùng vẫn giữ nguyên.\n\n", "Update failed, the current version is unchanged.\n\n") + x.Message, "TaskbarDao");
        }
    }

    void SetUpdateBusy(bool busy)
    {
        UpdateButton.IsEnabled = !busy;
        UpdateButton.Opacity = busy ? 0.5 : 1;
    }

    static void DeleteOldVersion()
    {
        try { File.Delete(Environment.ProcessPath + ".old"); } // không có file thì không làm gì
        catch (Exception x) when (x is IOException or UnauthorizedAccessException) { } // còn bị giữ: lần mở sau xóa
    }
}
