using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using TaskbarDao.Services;

namespace TaskbarDao;

/// <summary>Phần khung: chỗ đứng của thanh, taskbar gốc và danh sách cửa sổ.</summary>
public partial class BarWindow : Window
{
    const double BarHeight = 56; // đơn vị WPF
    const int GwlExStyle = -20, WsExNoActivate = 0x08000000, WsExToolWindow = 0x80;
    const int WmDisplayChange = 0x7E, WmMouseActivate = 0x21, MaNoActivate = 3;
    const uint EvForeground = 3, EvShow = 0x8002;

    readonly int _taskbarCreated = Native.RegisterWindowMessage("TaskbarCreated");
    readonly ObservableCollection<WindowItem> _windows = [];
    readonly DispatcherTimer _refresh = new() { Interval = TimeSpan.FromMilliseconds(100) };
    readonly List<IntPtr> _hooks = [];
    readonly Native.WinEventProc _onWinEvent; // giữ tham chiếu để bộ dọn rác không thu hồi
    IntPtr _hwnd, _foreground;
    AppBar _appBar = null!;
    bool _trayPeek;
    long _searchClickUntil; // chỉ dời bảng Search khi nó mở từ nút kính lúp

    public BarWindow()
    {
        InitializeComponent();
        WindowItems.ItemsSource = _windows;
        _onWinEvent = OnWinEvent;
        _refresh.Tick += (_, _) => { _refresh.Stop(); RefreshWindows(); };
        SourceInitialized += OnSourceInitialized;
        Closed += OnClosed;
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
        var guard = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
        guard.Tick += (_, _) => { if (!_trayPeek && NativeTaskbar.IsVisible) NativeTaskbar.Hide(); };
        guard.Start();

        // Sự kiện: đổi cửa sổ, thu nhỏ, hiện/ẩn/đóng, đổi tên, chuyển desktop ảo.
        foreach (var (min, max) in new (uint, uint)[] { (3, 3), (0x16, 0x17), (0x8001, 0x8003), (0x800C, 0x800C), (0x8017, 0x8018) })
            _hooks.Add(Native.SetWinEventHook(min, max, IntPtr.Zero, _onWinEvent, 0, 0, 0));
        RefreshWindows();

        StartWidgets();
    }

    void OnClosed(object? sender, EventArgs e)
    {
        foreach (var h in _hooks) Native.UnhookWinEvent(h);
        _traffic.Save();
        _appBar.Remove();
        Application.Current.Shutdown();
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
        else if (msg == AppBar.CallbackMessage && (int)w == AppBar.FullScreenApp && !_trayPeek)
            Visibility = l != IntPtr.Zero ? Visibility.Hidden : Visibility.Visible;
        return IntPtr.Zero;
    }

    void OnWinEvent(IntPtr hook, uint ev, IntPtr hwnd, int idObject, int idChild, uint thread, uint time)
    {
        if (hwnd == IntPtr.Zero || idObject != 0 || idChild != 0) return; // chỉ quan tâm cửa sổ, bỏ qua thành phần con
        if (ev == EvShow && !_trayPeek && Native.Class(hwnd) == "Shell_TrayWnd") { NativeTaskbar.Hide(); return; }
        if (ev == EvForeground)
        {
            if (Environment.TickCount64 < _searchClickUntil) MoveSearchToButton(hwnd);
            if (!SyncForeground()) return;
        }
        if (!_refresh.IsEnabled) _refresh.Start(); // gom nhiều sự kiện liền nhau thành một lần làm mới
    }

    /// <summary>
    /// Windows luôn vẽ bảng Search ở giữa một cửa sổ phủ kín màn hình.
    /// Dời cả cửa sổ đó sang trái để bảng nằm ngay trên nút kính lúp.
    /// </summary>
    void MoveSearchToButton(IntPtr search)
    {
        const double panelWidth = 500, margin = 8; // đơn vị WPF, đo trên Windows 11 build 26320
        int screen = Native.GetSystemMetrics(0);
        if (Native.Class(search) != "ShellUXFrameWindowClass"
            || !Native.GetWindowRect(search, out var r) || r.Right - r.Left != screen) return; // bản Windows khác: để nguyên
        _searchClickUntil = 0;
        double scale = Native.GetDpiForWindow(_hwnd) / 96.0;
        double button = SearchButton.TranslatePoint(new Point(SearchButton.ActualWidth / 2, 0), this).X;
        double left = Math.Max(margin, button - panelWidth / 2); // không để tràn mép trái
        int x = (int)Math.Round((left + panelWidth / 2) * scale - screen / 2.0);
        const uint noSize = 0x1, noZOrder = 0x4, noActivate = 0x10;
        Native.SetWindowPos(search, IntPtr.Zero, x, r.Top, 0, 0, noSize | noZOrder | noActivate);
    }

    /// <summary>Hỏi Windows cửa sổ nào đang ở trước. Trả về false nếu không đổi.</summary>
    bool SyncForeground()
    {
        var now = Native.GetForegroundWindow();
        if (now == IntPtr.Zero || now == _foreground) return false;
        Native.GetWindowThreadProcessId(now, out uint pid);
        if (pid == Environment.ProcessId) return false; // menu của chính thanh này
        if (Native.Class(now) is "Shell_TrayWnd" or "TopLevelWindowForOverflowXamlIsland") return false; // taskbar gốc, bảng icon ẩn
        _foreground = now;
        return true;
    }

    void RefreshWindows()
    {
        SyncForeground();
        var current = WindowList.GetWindows();
        for (int i = _windows.Count - 1; i >= 0; i--)
            if (!current.Contains(_windows[i].Handle)) _windows.RemoveAt(i);
        foreach (var h in current)
        {
            var item = _windows.FirstOrDefault(x => x.Handle == h);
            if (item == null)
            {
                var icon = WindowList.GetIconHandle(h);
                _windows.Add(item = new WindowItem(h) { IconHandle = icon, Icon = WindowList.GetIcon(h, icon) });
            }
            item.Title = Native.Text(h);
            bool active = h == _foreground && !Native.IsIconic(h);
            if (active && !item.IsActive) // nhiều cửa sổ quá thì cuộn tới cái đang dùng
                Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () =>
                    (WindowItems.ItemContainerGenerator.ContainerFromItem(item) as FrameworkElement)?.BringIntoView());
            item.IsActive = active;
        }
    }

    /// <summary>App có thể đổi icon sau khi mở: web app của Chrome mở ra với icon trống rồi mới có icon thật.</summary>
    async Task RefreshIcons()
    {
        var items = _windows.ToList();
        // App đang treo trả lời chậm, nên hỏi ở luồng phụ để thanh không khựng.
        var icons = await Task.Run(() => items.ConvertAll(x => WindowList.GetIconHandle(x.Handle)));
        foreach (var (item, icon) in items.Zip(icons))
        {
            if (icon == item.IconHandle || WindowList.GetIcon(item.Handle, icon) is not { } image) continue;
            item.IconHandle = icon;
            item.Icon = image;
        }
    }

    /// <summary>Mở bảng icon ẩn ngay trên nút mũi tên; bấm lần nữa thì đóng.</summary>
    async void ToggleHiddenIcons()
    {
        if (_trayPeek) return;
        if (NativeTaskbar.HiddenIconsOpen) { Native.SetForegroundWindow(_foreground); return; } // mất focus thì bảng tự đóng
        _trayPeek = true;
        var panel = await Task.Run(NativeTaskbar.OpenHiddenIcons);
        if (panel == IntPtr.Zero) { PeekTray(); return; }
        NativeTaskbar.Hide();
        _trayPeek = false;

        Native.GetWindowRect(panel, out var r);
        Native.GetWindowRect(_hwnd, out var bar);
        double scale = Native.GetDpiForWindow(_hwnd) / 96.0;
        int width = r.Right - r.Left, height = r.Bottom - r.Top;
        int center = (int)(TrayButton.TranslatePoint(new Point(TrayButton.ActualWidth / 2, 0), this).X * scale);
        int x = Math.Min(bar.Left + center - width / 2, bar.Right - width);
        const uint noSize = 0x1, noZOrder = 0x4, noActivate = 0x10;
        Native.SetWindowPos(panel, IntPtr.Zero, x, bar.Top - height, 0, 0, noSize | noZOrder | noActivate);
    }

    /// <summary>Hiện taskbar gốc cho tới khi chuột rời khỏi nó khoảng 3 giây.</summary>
    void PeekTray()
    {
        _trayPeek = true;
        Visibility = Visibility.Hidden;
        NativeTaskbar.ShowTemporarily();
        int away = 0;
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
        timer.Tick += (_, _) =>
        {
            away = NativeTaskbar.IsInUse() ? 0 : away + 1;
            if (away < 6) return;
            timer.Stop();
            _trayPeek = false;
            NativeTaskbar.Hide();
            Visibility = Visibility.Visible;
            Place();
        };
        timer.Start();
    }
}
