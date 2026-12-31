using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using TaskbarDao.Services;

namespace TaskbarDao;

public partial class BarWindow : Window
{
    const double BarHeight = 56; // đơn vị WPF
    const int GwlExStyle = -20, WsExNoActivate = 0x08000000, WsExToolWindow = 0x80;
    const int WmDisplayChange = 0x7E, WmMouseActivate = 0x21, MaNoActivate = 3;

    readonly int _taskbarCreated = Native.RegisterWindowMessage("TaskbarCreated");
    IntPtr _hwnd;
    AppBar _appBar = null!;
    bool _trayPeek;

    public BarWindow()
    {
        InitializeComponent();
        SourceInitialized += OnSourceInitialized;
        Closed += (_, _) => { _appBar.Remove(); Application.Current.Shutdown(); };
    }

    void OnSourceInitialized(object? sender, EventArgs e)
    {
        _hwnd = new WindowInteropHelper(this).Handle;
        // Bấm vào thanh không cướp focus của cửa sổ đang làm việc.
        var ex = Native.GetWindowLongPtr(_hwnd, GwlExStyle);
        Native.SetWindowLongPtr(_hwnd, GwlExStyle, ex | WsExNoActivate | WsExToolWindow);
        HwndSource.FromHwnd(_hwnd)!.AddHook(WndProc);

        _appBar = new AppBar(_hwnd);
        NativeTaskbar.Hide();
        Place();

        // Explorer đôi khi tự hiện lại taskbar gốc, nên kiểm tra định kỳ.
        var guard = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        guard.Tick += (_, _) => { if (!_trayPeek && NativeTaskbar.IsVisible) NativeTaskbar.Hide(); };
        guard.Start();
    }

    void Place()
    {
        double scale = Native.GetDpiForWindow(_hwnd) / 96.0;
        var r = _appBar.Reserve((int)Math.Round(BarHeight * scale));
        const uint noActivate = 0x10, noZOrder = 0x4;
        Native.SetWindowPos(_hwnd, IntPtr.Zero, r.Left, r.Top, r.Right - r.Left, r.Bottom - r.Top, noActivate | noZOrder);
    }

    IntPtr WndProc(IntPtr hwnd, int msg, IntPtr w, IntPtr l, ref bool handled)
    {
        if (msg == WmMouseActivate) { handled = true; return MaNoActivate; }
        if (msg == _taskbarCreated)
        {
            // Explorer vừa khởi động lại: đăng ký lại từ đầu.
            NativeTaskbar.Hide();
            Place();
        }
        else if (msg == WmDisplayChange) Dispatcher.BeginInvoke(Place);
        else if (msg == AppBar.CallbackMessage && (int)w == AppBar.FullScreenApp)
            Visibility = l != IntPtr.Zero ? Visibility.Hidden : Visibility.Visible;
        return IntPtr.Zero;
    }
}
