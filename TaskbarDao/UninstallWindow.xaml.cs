using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using TaskbarDao.Services;

namespace TaskbarDao;

/// <summary>Gỡ phần mềm theo 3 bước: chọn app, chờ trình gỡ của app chạy xong, tự tick thư mục sót để chuyển vào Thùng rác.</summary>
public partial class UninstallWindow : Window
{
    enum Step { Choose, Waiting, Leftovers }

    sealed class Row
    {
        public required string Path { get; init; }
        public required string Why { get; init; }
        public required Brush WhyColor { get; init; }
        public required string Details { get; init; }
        public required string OpenText { get; init; }
        public required bool CanDelete { get; init; }
        public required Action Changed { get; init; }
        bool _checked; // luôn bắt đầu bằng không tick
        public bool Checked { get => _checked; set { _checked = value; Changed(); } }
    }

    readonly Func<string, string, string> T;
    List<InstalledApp> _apps = [];
    List<Row> _rows = [];
    Step _step;
    int _run; // tăng lên thì lần chờ cũ tự dừng

    public UninstallWindow(Func<string, string, string> translate, InstalledApp? selected)
    {
        T = translate;
        InitializeComponent();
        Title = T("Gỡ phần mềm", "Uninstall apps");
        Closed += (_, _) => _run++;
        ShowApps(selected);
    }

    void Show(Step step, string heading, string? action)
    {
        _step = step;
        Heading.Text = heading;
        Filter.Visibility = Apps.Visibility = step == Step.Choose ? Visibility.Visible : Visibility.Collapsed;
        Busy.Visibility = step == Step.Waiting ? Visibility.Visible : Visibility.Collapsed;
        LeftoverArea.Visibility = step == Step.Leftovers ? Visibility.Visible : Visibility.Collapsed;
        BackButton.Content = step == Step.Choose ? T("Đóng", "Close") : T("Về danh sách", "Back to list");
        ActionButton.Visibility = action == null ? Visibility.Collapsed : Visibility.Visible;
        ActionButton.Content = action;
        ActionButton.IsEnabled = false;
    }

    // ---------- Bước 1: chọn app ----------

    void ShowApps(InstalledApp? selected)
    {
        _run++;
        _apps = Uninstaller.GetApps();
        Filter.Text = "";
        Show(Step.Choose, T("Chọn app muốn gỡ. Gõ tên để tìm nhanh.", "Choose an app to uninstall. Type to search."), T("Gỡ cài đặt…", "Uninstall…"));
        Apps.ItemsSource = _apps;
        Apps.SelectedItem = selected == null ? null : _apps.Find(a => a.KeyPath == selected.KeyPath && a.Hive == selected.Hive && a.View == selected.View);
        if (Apps.SelectedItem != null) Dispatcher.BeginInvoke(() => Apps.ScrollIntoView(Apps.SelectedItem), System.Windows.Threading.DispatcherPriority.Loaded);
    }

    void Filter_Changed(object s, TextChangedEventArgs e)
    {
        var key = Uninstaller.Key(Filter.Text);
        Apps.ItemsSource = _apps.Where(a => Uninstaller.Key(a.Name).Contains(key)).ToList();
    }

    void Apps_Changed(object s, SelectionChangedEventArgs e) { if (_step == Step.Choose) ActionButton.IsEnabled = Apps.SelectedItem != null; }

    void Back_Click(object s, RoutedEventArgs e) { if (_step == Step.Choose) Close(); else ShowApps(null); }

    void Action_Click(object s, RoutedEventArgs e) { if (_step == Step.Choose) Uninstall((InstalledApp)Apps.SelectedItem); else Recycle(); }

    // ---------- Bước 2: chạy trình gỡ và chờ ----------

    async void Uninstall(InstalledApp app)
    {
        // Một số trình gỡ chạy luôn, không hỏi lại.
        if (MessageBox.Show(this, T($"Gỡ \"{app.Name}\" khỏi máy?", $"Uninstall \"{app.Name}\" from this PC?"), Title,
                MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes) return;
        try { Uninstaller.Run(app); }
        catch (Win32Exception e) when (e.NativeErrorCode == 1223) { return; } // bấm No ở hộp hỏi quyền quản trị
        catch (Exception e) when (e is Win32Exception or FileNotFoundException)
        {
            MessageBox.Show(this, T("Không mở được trình gỡ:\n", "Cannot start the uninstaller:\n") + e.Message, Title);
            return;
        }
        int run = ++_run;
        Show(Step.Waiting, T($"Đang chờ trình gỡ của \"{app.Name}\" chạy xong.\nNếu bạn hủy trong trình gỡ thì bấm \"Về danh sách\".",
            $"Waiting for the \"{app.Name}\" uninstaller to finish.\nIf you cancel it there, click \"Back to list\"."), null);
        // Nhiều trình gỡ tự chép ra chỗ khác rồi chạy tiếp, nên không chờ tiến trình mà chờ app biến mất khỏi Windows.
        while (Uninstaller.IsInstalled(app)) { await Task.Delay(1000); if (run != _run) return; }
        await Task.Delay(3000); // trình gỡ thường xóa nốt file sau khi xóa tên app
        if (run != _run) return;
        var rows = await Task.Run(() => Uninstaller.FindLeftovers(app, Uninstaller.GetApps()).Select(MakeRow).ToList());
        if (run == _run) ShowLeftovers(app, rows);
    }

    // ---------- Bước 3: thư mục sót ----------

    Row MakeRow(Leftover l)
    {
        var (bytes, newest) = Uninstaller.Measure(l.Path);
        var why = l.Reason switch
        {
            Reason.InstallFolder => T("Chắc chắn cao: đúng thư mục app này đã cài vào", "High confidence: this is where the app was installed"),
            Reason.PublisherAndName => T("Chắc chắn cao: trùng cả tên hãng và tên app", "High confidence: both publisher and app name match"),
            Reason.SameName => T("Khá chắc: trùng tên app", "Fairly sure: same name as the app"),
            Reason.SameExeName => T("Nên mở ra xem: chỉ trùng tên file chạy của app", "Check first: only matches the app's program file name"),
            _ => T("Nên mở ra xem: tên chỉ gần giống, có thể của app khác", "Check first: the name is only similar and may belong to another app"),
        };
        if (l.Personal) why = T("Chỉ để bạn biết: có thể chứa file bạn tự tạo, app không xóa chỗ này", "For your information: may contain files you created, so it cannot be removed here");
        return new Row
        {
            Path = l.Path, Why = why, CanDelete = !l.Personal, OpenText = T("Mở", "Open"), Changed = ShowTotal,
            WhyColor = l.Personal ? Brushes.LightGray : l.Reason >= Reason.SameExeName ? Brushes.Orange : Brushes.LightGreen,
            Details = (bytes < 1048576 ? "<1 MB" : DailyTraffic.Format(bytes)) + (newest is { } d ? T(" · sửa lần cuối ", " · last changed ") + d.ToString("dd-MMM-yyyy", CultureInfo.InvariantCulture) : T(" · trống", " · empty")),
        };
    }

    void ShowLeftovers(InstalledApp app, List<Row> rows)
    {
        _rows = rows;
        Leftovers.ItemsSource = rows;
        var done = T($"Đã gỡ \"{app.Name}\".", $"\"{app.Name}\" was uninstalled.");
        if (rows.Count == 0) { Show(Step.Leftovers, done + T(" Không tìm thấy thư mục nào còn sót.", " No leftover folders found."), null); return; }
        Show(Step.Leftovers, done + T(" Các thư mục dưới đây có thể là dữ liệu còn sót. Không chắc thì bấm Mở để xem, hoặc để trống.",
            " These folders may be leftover data. If unsure, click Open to look inside, or leave them unticked."), "");
        ShowTotal();
    }

    void ShowTotal()
    {
        var chosen = _rows.Where(r => r.Checked).ToList();
        ActionButton.IsEnabled = chosen.Count > 0;
        ActionButton.Content = T("Chuyển vào Thùng rác", "Move to Recycle Bin") + (chosen.Count > 0 ? $" ({chosen.Count})" : "");
    }

    void Open_Click(object s, RoutedEventArgs e) => Process.Start("explorer.exe", $"\"{((Row)((Button)s).DataContext).Path}\"")?.Dispose();

    async void Recycle()
    {
        var chosen = _rows.Where(r => r.Checked).ToList();
        var owner = new WindowInteropHelper(this).Handle;
        IsEnabled = false;
        var finished = new TaskCompletionSource();
        var t = new Thread(() => { Uninstaller.Recycle(chosen.Select(r => r.Path), owner); finished.SetResult(); }) { IsBackground = true };
        t.SetApartmentState(ApartmentState.STA);
        t.Start();
        await finished.Task;
        IsEnabled = true;
        _rows = _rows.Where(r => Directory.Exists(r.Path)).ToList(); // mục nào còn trên đĩa thì vẫn hiện
        Leftovers.ItemsSource = _rows;
        int left = chosen.Count(r => Directory.Exists(r.Path));
        Heading.Text = T($"Đã chuyển {chosen.Count - left} thư mục vào Thùng rác. Chọn nhầm thì mở Thùng rác để khôi phục.",
                $"Moved {chosen.Count - left} folder(s) to the Recycle Bin. You can restore them from there.")
            + (left > 0 ? T($" Còn {left} thư mục chưa chuyển được, có thể đang được dùng.", $" {left} folder(s) could not be moved; they may be in use.") : "");
        ShowTotal();
        if (_rows.Count == 0) ActionButton.Visibility = Visibility.Collapsed;
    }
}
