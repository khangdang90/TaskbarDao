using System.Diagnostics;
using System.Windows;
using TaskbarDao.Services;

namespace TaskbarDao;

public partial class App : Application
{
    Mutex? _single;
    BarWindow? _bar;
    int _originalState, _watchdogId;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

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
