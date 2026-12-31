using System.Diagnostics;
using System.Windows;
using TaskbarDao.Services;

namespace TaskbarDao;

public partial class App : Application
{
    Mutex? _single;
    BarWindow? _bar;
    int _originalState;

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

        _single = new Mutex(true, "TaskbarDao.SingleInstance", out bool first);
        if (!first) { Shutdown(); return; }

        _originalState = NativeTaskbar.GetState();
        // Watchdog phải chạy TRƯỚC khi ẩn taskbar.
        Process.Start(new ProcessStartInfo(Environment.ProcessPath!)
        {
            ArgumentList = { "--watchdog", Environment.ProcessId.ToString(), _originalState.ToString() },
            UseShellExecute = false,
        })!.Dispose();

        _bar = new BarWindow();
        _bar.Show();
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
