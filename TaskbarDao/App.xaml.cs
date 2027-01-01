using System.Diagnostics;
using System.Globalization;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using TaskbarDao.Services;

namespace TaskbarDao;

public partial class App : Application
{
    /// <summary>Tên hiện cho người dùng. File exe, kho GitHub và thư mục dữ liệu vẫn tên TaskbarDao để nút Cập nhật và cài đặt cũ dùng tiếp được.</summary>
    public const string DisplayName = "Window Islands Taskbar";

    Mutex? _single;
    BarWindow? _bar;
    int _originalState, _watchdogId;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        // Thanh nhỏ nên vẽ bằng CPU là đủ; dùng card đồ họa thì driver chiếm thêm khoảng 100 MB RAM.
        RenderOptions.ProcessRenderMode = RenderMode.SoftwareOnly;

        // Chế độ canh gác: chờ tiến trình chính biến mất rồi trả lại taskbar gốc.
        if (e.Args is ["--watchdog", var pid, var state])
        {
            RunWatchdog(int.Parse(pid), int.Parse(state));
            Shutdown();
            return;
        }
        // Cứu bằng tay: TaskbarDao.exe --restore
        if (e.Args is ["--restore"])
        {
            NativeTaskbar.Restore(0);
            Shutdown();
            return;
        }

        // Vừa cập nhật xong: chờ bản cũ và tiến trình canh gác của nó thoát hẳn,
        // để taskbar gốc về đúng trạng thái ban đầu trước khi ghi nhớ lại.
        if (e.Args is ["--after-update", var oldApp, var oldWatchdog])
            foreach (var id in new[] { oldApp, oldWatchdog })
                try { using var old = Process.GetProcessById(int.Parse(id)); old.WaitForExit(15000); }
                catch (ArgumentException) { /* đã thoát rồi */ }

        _single = new Mutex(true, "TaskbarDao.SingleInstance", out bool first);
        if (!first) { Shutdown(); return; }

        if (StoreApp.IsStore && !AskToReplace()) { Shutdown(); return; }

        _originalState = NativeTaskbar.RememberState();
        // Watchdog phải chạy TRƯỚC khi ẩn taskbar.
        using (var watchdog = Process.Start(new ProcessStartInfo(Environment.ProcessPath!)
        {
            ArgumentList = { "--watchdog", Environment.ProcessId.ToString(), _originalState.ToString() },
            UseShellExecute = false,
        })!)
            _watchdogId = watchdog.Id;

        _bar = new BarWindow();
        _bar.Show();
    }

    /// <summary>Quy định 10.2.8 của Store: phải hỏi trước khi đổi giao diện Windows. Chỉ hỏi lần đầu.</summary>
    static bool AskToReplace()
    {
        var config = Config.Load(StoreApp.ConfigPath);
        if (config.ReplaceAccepted) return true;
        bool vi = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "vi";
        var answer = MessageBox.Show(vi
            ? DisplayName + " sẽ ẩn taskbar của Windows và hiện thanh mới thay vào đó.\n\nThoát app (chuột phải vào thanh, chọn Thoát) là taskbar của Windows hiện lại như cũ.\n\nBạn đồng ý chứ?"
            : DisplayName + " will hide the Windows taskbar and show its own bar instead.\n\nExit the app (right-click the bar, choose Exit) and the Windows taskbar comes back as it was.\n\nDo you want to continue?",
            DisplayName, MessageBoxButton.YesNo, MessageBoxImage.Question);
        if (answer != MessageBoxResult.Yes) return false;
        config.ReplaceAccepted = true;
        config.Language = vi ? "vi" : "en";
        config.Save(StoreApp.ConfigPath);
        return true;
    }

    /// <summary>Mở bản mới vừa thay; nó tự chờ bản này thoát xong.</summary>
    public void StartUpdated()
    {
        Process.Start(new ProcessStartInfo(Environment.ProcessPath!)
        {
            ArgumentList = { "--after-update", Environment.ProcessId.ToString(), _watchdogId.ToString() },
            UseShellExecute = false,
        })!.Dispose();
    }

    static void RunWatchdog(int pid, int state)
    {
        try { using var main = Process.GetProcessById(pid); main.WaitForExit(); }
        catch (ArgumentException) { /* tiến trình chính đã thoát */ }
        NativeTaskbar.Restore(state);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        if (_bar != null) NativeTaskbar.Restore(_originalState);
        base.OnExit(e);
    }
}
