using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using TaskbarDao.Services;

namespace TaskbarDao;

/// <summary>Phần tiện ích: đồng hồ, thông số máy, Wi-Fi, nhạc, nhóm app và các menu.</summary>
public partial class BarWindow
{
    const ushort VkWin = 0x5B, VkS = 0x53, VkA = 0x41, VkN = 0x4E;

    static readonly string ConfigPath = StoreApp.ConfigPath;
    static readonly string TrafficPath = Path.Combine(StoreApp.DataFolder, "traffic.json");
    static readonly bool IsWindows11 = Environment.OSVersion.Version.Build >= 22000;

    readonly SystemStats _stats = new();
    readonly Media _media = new();
    readonly DailyTraffic _traffic = new(TrafficPath, DateOnly.FromDateTime(DateTime.Now));
    Config _config = new();
    (int, int)? _shownDesktops;
    List<DriveEntry> _drives = [];

    bool English => _config.Language == "en";

    /// <summary>Chọn câu theo ngôn ngữ riêng của thanh, không phụ thuộc ngôn ngữ Windows.</summary>
    string T(string vi, string en) => English ? en : vi;

    static Brush Accent => SystemColors.AccentColorLight2Brush;

    async void StartWidgets()
    {
        Logo.Fill = Accent;
        UpdateButton.Visibility = Show(!StoreApp.IsStore); // bản Store do Microsoft Store cập nhật
        LoadConfig();
        await UpdateGlass();
        for (int tick = 0; ; tick++)
        {
            // Đo ở luồng phụ để thanh không bị khựng.
            var sample = await Task.Run(_stats.Sample);
            _traffic.Add(sample.DownBytes, DateOnly.FromDateTime(DateTime.Now));
            if (tick % 60 == 59) _traffic.Save();

            CpuRam.Text = $"CPU {sample.CpuPercent:0}%\nRAM {sample.RamPercent:0}%";
            ShowNetwork(sample);
            ShowBattery();
            if (tick % 3 == 0) await UpdateGlass();
            if (tick % 3 == 0) { _drives = await Task.Run(Drives.Get); ShowDrives(); }
            if (tick % 3 == 0) ShowRecycleBin(await Task.Run(QueryRecycleBin));
            if (tick % 3 == 0) ShowWifi(await Task.Run(Network.Get));
            if (SyncForeground()) RefreshWindows(); // phòng khi lỡ mất sự kiện
            await RefreshIcons();
            ShowClocks();
            ShowDesktops();
            ShowMedia(await _media.GetAsync());
            if (tick == 10) DeleteOldVersion(); // bản này chạy ổn rồi mới bỏ bản cũ

            await Task.Delay(1000 - DateTime.Now.Millisecond); // khớp đầu giây để đồng hồ không trễ
        }
    }

    // ---------- Hiển thị ----------

    void ShowNetwork(StatsSample s)
    {
        var lines = new List<string>();
        if (_config.ShowUpload) lines.Add("↑ " + SystemStats.FormatRate(s.UpBytesPerSec));
        if (_config.ShowDownload) lines.Add("↓ " + SystemStats.FormatRate(s.DownBytesPerSec));
        NetRate.Text = string.Join("\n", lines);
        NetRate.Visibility = Show(lines.Count > 0);
        NetDay.Text = T("Hôm nay", "Today") + "\n" + DailyTraffic.Format(_traffic.Bytes);
        NetDay.Visibility = Show(_config.ShowDailyDownload);
    }

    void ShowWifi(NetworkState? n)
    {
        WifiGlyph.Text = n switch
        {
            null => "\uF384",               // không có mạng
            { Bars: null } => "\uE839",     // dây mạng
            { Bars: >= 4 } => "\uE701",
            { Bars: 3 } => "\uE874",
            { Bars: 2 } => "\uE873",
            _ => "\uE872",
        };
        WifiName.Text = n?.Name;
        WifiName.Visibility = Show(n is { Bars: not null }); // chỉ Wi-Fi mới có tên; dây mạng thì để icon
        WifiButton.Foreground = n is { Internet: true } ? Foreground : Brushes.Orange;
        var state = n == null ? T("Không có mạng", "Not connected")
            : n.Name + (n.Internet ? "" : T(" (không có Internet)", " (no Internet)"));
        SetTip(WifiButton, state + T(". Bấm: chọn Wi-Fi", ". Click: choose Wi-Fi"));
    }

    /// <summary>Tên Wi-Fi bị cắt thì cho chữ chạy tới cuối rồi chạy về, lặp lại đến khi chuột rời đi.</summary>
    void Wifi_MouseEnter(object s, MouseEventArgs e)
    {
        double shown = WifiNameArea.ActualWidth;
        WifiName.MaxWidth = double.PositiveInfinity;
        WifiName.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        double hidden = WifiName.DesiredSize.Width - shown;
        if (hidden < 1) { WifiName.MaxWidth = 64; return; } // tên đã hiện đủ
        WifiNameArea.Width = shown; // giữ nguyên bề rộng nút
        var run = TimeSpan.FromSeconds(hidden / 30);
        var hold = TimeSpan.FromSeconds(0.7);
        var move = new DoubleAnimationUsingKeyFrames { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever };
        move.KeyFrames.Add(new DiscreteDoubleKeyFrame(0, TimeSpan.Zero));
        move.KeyFrames.Add(new LinearDoubleKeyFrame(0, hold));
        move.KeyFrames.Add(new LinearDoubleKeyFrame(-hidden, hold + run));
        move.KeyFrames.Add(new LinearDoubleKeyFrame(-hidden, hold + run + hold));
        var shift = new TranslateTransform();
        WifiName.RenderTransform = shift;
        shift.BeginAnimation(TranslateTransform.XProperty, move);
    }

    void Wifi_MouseLeave(object s, MouseEventArgs e)
    {
        WifiName.RenderTransform = null;
        WifiName.MaxWidth = 64;
        WifiNameArea.Width = double.NaN;
    }

    static void SetTip(FrameworkElement e, string text)
    {
        e.ToolTip = text;
        AutomationProperties.SetName(e, text);
    }

    void ShowBattery()
    {
        var p = System.Windows.Forms.SystemInformation.PowerStatus;
        bool has = (p.BatteryChargeStatus & System.Windows.Forms.BatteryChargeStatus.NoSystemBattery) == 0 && p.BatteryLifePercent <= 1;
        BatteryButton.Visibility = Show(has);
        if (!has) return;
        int percent = (int)Math.Round(p.BatteryLifePercent * 100), level = percent / 10;
        bool plugged = p.PowerLineStatus == System.Windows.Forms.PowerLineStatus.Online;
        // Bộ icon của Windows xếp liên tiếp theo mức pin, riêng mức đầy nằm chỗ khác.
        int glyph = plugged ? (level >= 9 ? 0xE83E : 0xE85A + level) : (level == 10 ? 0xE83F : 0xE850 + level);
        BatteryGlyph.Text = ((char)glyph).ToString();
        BatteryText.Text = percent + "%";
        BatteryText.Foreground = percent <= 15 && !plugged ? Brushes.Orange : Foreground;
    }

    void ShowClocks()
    {
        var c = CultureInfo.InvariantCulture;
        TimeZoneInfo.ClearCachedData(); // đổi múi giờ trong Windows là thanh đổi theo ngay
        var local = DateTimeOffset.Now;
        LocalTime.Text = local.ToString("HH:mm", c);
        LocalDate.Text = local.ToString("dd-MMM", c) + " · " + TimeZoneLabel.Format(local.Offset);
    }

    void Clock_Click(object s, RoutedEventArgs e)
    {
        var c = CultureInfo.InvariantCulture;
        var utc = DateTime.UtcNow;
        OpenMenu(s,
            new MenuItem { Header = "UTC  " + utc.ToString("HH:mm · dd-MMM-yyyy", c), FontSize = 15, FontWeight = FontWeights.SemiBold },
            new Separator(),
            // Windows 10 gộp thông báo vào Win+A.
            Entry(T("Mở lịch và thông báo", "Open calendar and notifications"), () => Native.PressKeys(VkWin, IsWindows11 ? VkN : VkA)));
    }

    void ShowDrives()
    {
        // Chỉ dựng lại nút khi thêm hoặc bớt ổ; còn lại chỉ cập nhật dung lượng.
        if (!DriveButtons.Children.Cast<Button>().Select(b => (string)b.Tag).SequenceEqual(_drives.Select(d => d.Letter)))
        {
            DriveButtons.Children.Clear();
            foreach (var d in _drives)
            {
                var top = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
                top.Children.Add(new TextBlock { Text = "\uEDA2", FontFamily = (FontFamily)FindResource("Glyphs"), FontSize = 15, VerticalAlignment = VerticalAlignment.Center });
                top.Children.Add(new TextBlock { Text = d.Letter, FontSize = 11, Margin = new Thickness(3, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center });
                var content = new StackPanel(); // % đã dùng nằm dưới icon và chữ ổ cho hẹp
                content.Children.Add(top);
                content.Children.Add(new TextBlock { FontSize = 10.5, HorizontalAlignment = HorizontalAlignment.Center });
                var b = new Button { Style = (Style)FindResource("Btn"), Content = content, Tag = d.Letter, Padding = new Thickness(5, 0, 5, 0) };
                b.Click += (_, _) => Launch("explorer.exe", d.Letter + "\\");
                b.MouseRightButtonUp += (s, e) =>
                {
                    if (!_drives.Any(x => x.Letter == d.Letter && x.Removable)) return; // ổ trong máy: vẫn mở menu của đảo
                    e.Handled = true;
                    OpenMenu(s, Entry(T($"Thoát ổ {d.Letter}", $"Eject {d.Letter}"), () => EjectDrive(d.Letter)));
                };
                DriveButtons.Children.Add(b);
            }
        }
        foreach (var (b, d) in DriveButtons.Children.Cast<Button>().Zip(_drives))
        {
            var used = (TextBlock)((StackPanel)b.Content).Children[1];
            used.Text = d.UsedPercent + "%";
            used.Visibility = Show(d.UsedPercent != null);
            SetTip(b, $"{d.Letter} {d.Label}".TrimEnd() + (d.UsedPercent is { } u ? T($" · đã dùng {u}%", $" · {u}% used") : "")
                + (d.FreeBytes is { } free ? T(" · còn trống ", " · free ") + DailyTraffic.Format(free) : ""));
        }
    }

    async void EjectDrive(string letter)
    {
        // Lệnh Eject của Explorer cần luồng STA riêng; chờ ở đó để thanh không đứng.
        var result = new TaskCompletionSource<bool>();
        var t = new Thread(() => { try { result.SetResult(Drives.Eject(letter)); } catch (Exception e) { result.SetException(e); } }) { IsBackground = true };
        t.SetApartmentState(ApartmentState.STA);
        t.Start();
        bool done = false;
        try { done = await result.Task; } catch (COMException) { } // Explorer đang khởi động lại: báo như chưa thoát được
        _drives = await Task.Run(Drives.Get);
        ShowDrives(); // thoát được thì nút của ổ biến mất ngay
        if (!done) MessageBox.Show(T($"Chưa thoát được ổ {letter}, đừng rút vội.\n\nHãy đóng file và cửa sổ đang dùng ổ này rồi thử lại.",
            $"Could not eject {letter}. Do not unplug it yet.\n\nClose any files and windows using this drive, then try again."), App.DisplayName);
    }

    static Native.SHQUERYRBINFO QueryRecycleBin()
    {
        var bin = new Native.SHQUERYRBINFO { cbSize = Marshal.SizeOf<Native.SHQUERYRBINFO>() };
        Native.SHQueryRecycleBin(null, ref bin);
        return bin;
    }

    void ShowRecycleBin(Native.SHQUERYRBINFO bin)
    {
        RecycleBinSize.Text = bin.i64Size < 1048576 ? "<1 MB" : DailyTraffic.Format(bin.i64Size);
        RecycleBinSize.Visibility = Show(bin.i64NumItems > 0); // thùng trống thì chỉ còn icon
    }

    void ShowDesktops()
    {
        var now = VirtualDesktops.Get();
        if (now == _shownDesktops) return;
        _shownDesktops = now;
        Desktops.Children.Clear();
        if (now is not { Count: > 1 } d) return; // một desktop thì không cần hiện
        for (int i = 0; i < d.Count; i++)
        {
            int target = i;
            var b = new Button
            {
                Style = (Style)FindResource("Btn"), Content = (i + 1).ToString(), MinWidth = 26, Height = 26, Padding = new Thickness(4, 0, 4, 0),
                ToolTip = $"Desktop {i + 1}",
            };
            if (i == d.Current) { b.Background = new SolidColorBrush(Color.FromArgb(0x30, 255, 255, 255)); b.Foreground = Accent; }
            b.Click += async (_, _) => { await VirtualDesktops.SwitchToAsync(target); ShowDesktops(); };
            Desktops.Children.Add(b);
        }
    }

    void ShowMedia(NowPlaying? m)
    {
        MediaPanel.Visibility = Show(m != null);
        if (m == null) return;
        MediaTitle.Text = m.Title;
        MediaTitle.ToolTip = m.Artist.Length > 0 ? $"{m.Title} – {m.Artist}" : m.Title;
        PlayButton.Content = m.IsPlaying ? "\uE769" : "\uE768";
    }

    static Visibility Show(bool on) => on ? Visibility.Visible : Visibility.Collapsed;

    // ---------- Nút bấm ----------

    void Start_Click(object s, RoutedEventArgs e) => Native.PressKeys(VkWin);
    void Search_Click(object s, RoutedEventArgs e)
    {
        _searchClickUntil = Environment.TickCount64 + 2000;
        Native.PressKeys(VkWin, VkS);
    }
    void RecycleBin_Click(object s, RoutedEventArgs e) => Launch("explorer.exe", "shell:RecycleBinFolder");
    void RecycleBin_RightClick(object s, MouseButtonEventArgs e)
    {
        e.Handled = true; // không mở thêm menu của đảo
        var bin = QueryRecycleBin();
        if (bin.i64NumItems == 0) { OpenMenu(s, new MenuItem { Header = T("Thùng rác trống", "Recycle Bin is empty"), IsEnabled = false }); return; }
        OpenMenu(s,
            new MenuItem { Header = $"{bin.i64NumItems} {T("mục", "item(s)")} · {DailyTraffic.Format(bin.i64Size)}", IsEnabled = false },
            Entry(T("Dọn sạch Thùng rác…", "Empty Recycle Bin…"), () =>
            {
                // Windows tự hỏi lại trước khi xóa. Chạy ở luồng riêng để thanh không đứng khi xóa nhiều.
                var t = new Thread(() => Native.SHEmptyRecycleBin(_hwnd, null, 0)) { IsBackground = true };
                t.SetApartmentState(ApartmentState.STA);
                t.Start();
            }));
    }
    void Wifi_Click(object s, RoutedEventArgs e) => Launch("ms-availablenetworks:", "");
    void QuickSettings_Click(object s, RoutedEventArgs e) => Native.PressKeys(VkWin, VkA);
    void Language_Click(object s, RoutedEventArgs e) { _config.Language = English ? "vi" : "en"; SaveConfig(); ApplyLanguage(); }
    void Tray_Click(object s, RoutedEventArgs e) => ToggleHiddenIcons();
    void Tray_RightClick(object s, MouseButtonEventArgs e) { e.Handled = true; PeekTray(); }

    async void Media_Click(object s, RoutedEventArgs e)
    {
        await _media.SendAsync((string)((Button)s).Tag);
        await Task.Delay(200); // chờ app nhạc cập nhật trạng thái
        ShowMedia(await _media.GetAsync());
    }

    void Windows_Wheel(object s, MouseWheelEventArgs e) =>
        WindowScroll.ScrollToHorizontalOffset(WindowScroll.HorizontalOffset - e.Delta / 2.0);

    void Window_Click(object s, RoutedEventArgs e)
    {
        SyncForeground();
        WindowList.Toggle(Item(s).Handle, _foreground);
    }

    static WindowItem Item(object s) => (WindowItem)((FrameworkElement)s).DataContext;

    // ---------- Menu ----------

    void Window_RightClick(object s, MouseButtonEventArgs e)
    {
        e.Handled = true;
        var item = Item(s);
        var path = WindowList.GetLaunchPath(item.Handle);
        var pin = new MenuItem { Header = T("Ghim vào nhóm", "Pin to group"), IsEnabled = path != null && _config.Groups.Count > 0 };
        foreach (var g in _config.Groups)
            pin.Items.Add(Entry(GroupName(g), () => PinTo(g, path!, AppName(path!, item.Title))));
        var items = new List<object> { pin };
        if (path != null)
        {
            // App Store không để sót dữ liệu kiểu này; Windows tự gỡ trong Settings.
            if (path.StartsWith("shell:") && !path.Contains("._crx_")) items.Add(Entry(T("Gỡ trong Settings…", "Uninstall in Settings…"), () => Launch("ms-settings:appsfeatures", "")));
            else if (Uninstaller.Find(Uninstaller.GetApps(), path) is { } app) items.Add(Entry(T($"Gỡ {app.Name}…", $"Uninstall {app.Name}…"), () => OpenUninstaller(app)));
        }
        items.Add(new Separator());
        items.Add(Entry(T("Đóng cửa sổ", "Close window"), () => WindowList.Close(item.Handle)));
        OpenMenu(s, [.. items]);
    }

    UninstallWindow? _uninstaller;

    void OpenUninstaller(InstalledApp? app)
    {
        if (_uninstaller == null) // đang mở thì đưa lên trước, không ngắt việc đang làm
        {
            _uninstaller = new UninstallWindow(T, app);
            _uninstaller.Closed += (_, _) => _uninstaller = null;
            _uninstaller.Show();
        }
        _uninstaller.Activate();
    }

    void PinTo(AppGroup g, string path, string name)
    {
        if (g.Apps.Any(a => string.Equals(a.Path, path, StringComparison.OrdinalIgnoreCase))) return;
        g.Apps.Add(new PinnedApp { Name = name, Path = path });
        SaveConfig();
    }

    static string AppName(string path, string title)
    {
        if (!path.StartsWith("shell:"))
        {
            var d = FileVersionInfo.GetVersionInfo(path).FileDescription;
            return string.IsNullOrWhiteSpace(d) ? Path.GetFileNameWithoutExtension(path) : d;
        }
        if (WindowList.GetName(path) is { Length: > 0 } name) return name;
        return title.Split(" - ")[^1]; // "Tài liệu - Notepad" -> "Notepad"
    }

    void Group_Click(object s, RoutedEventArgs e)
    {
        var g = (AppGroup)((Button)s).Tag;
        var items = new List<object>();
        foreach (var app in g.Apps)
        {
            var m = Entry(app.Name, () => Launch(app.Path, app.Arguments));
            m.Icon = new Image { Source = WindowList.GetIcon(app.Path), Width = 16, Height = 16 };
            items.Add(m);
        }
        if (items.Count == 0)
            items.Add(new MenuItem { Header = T("Nhóm trống. Chuột phải vào app đang mở để ghim.", "Empty group. Right-click an open app to pin it."), IsEnabled = false });
        else
        {
            var unpin = new MenuItem { Header = T("Bỏ ghim", "Unpin") };
            foreach (var app in g.Apps) unpin.Items.Add(Entry(app.Name, () => { g.Apps.Remove(app); SaveConfig(); }));
            items.Add(new Separator());
            items.Add(unpin);
        }
        OpenMenu(s, [.. items]);
    }

    async void Clean_Click(object s, RoutedEventArgs e)
    {
        CleanButton.IsEnabled = false;
        CleanButton.Opacity = 0.4; // đang quét
        var junk = await Task.Run(Cleaner.ScanWindows);
        CleanButton.IsEnabled = true;
        CleanButton.Opacity = 1;
        MenuItem Info(string text) => new() { Header = text, IsEnabled = false };
        var uninstall = Entry(T("Gỡ phần mềm…", "Uninstall apps…"), () => OpenUninstaller(null));
        if (junk.Count == 0) { OpenMenu(CleanButton, Info(T("Không có rác cũ hơn 24 giờ", "No junk older than 24 hours")), new Separator(), uninstall); return; }
        var menu = OpenMenu(CleanButton,
            Info($"%TEMP%: {DailyTraffic.Format(Junk.Size(junk.Temp))} · {junk.Temp.Count} file"),
            Info($"{T("Cache Windows", "Windows cache")}: {DailyTraffic.Format(Junk.Size(junk.Cache))} · {junk.Cache.Count} file"),
            Info(T("Chỉ tính file cũ hơn 24 giờ", "Only files older than 24 hours")),
            new Separator(),
            Entry(T("Xóa hẳn ", "Permanently delete ") + DailyTraffic.Format(junk.TotalBytes), async () =>
            {
                CleanButton.IsEnabled = false;
                CleanButton.Opacity = 0.4;
                var (freed, skipped) = await Task.Run(() => Cleaner.Delete(junk));
                CleanButton.IsEnabled = true;
                CleanButton.Opacity = 1;
                OpenMenu(CleanButton, Info(T("Đã xóa ", "Deleted ") + DailyTraffic.Format(freed)
                    + (skipped > 0 ? T($", bỏ qua {skipped} file đang dùng", $", skipped {skipped} files in use") : "")));
                junk = null!;
                GC.Collect(2, GCCollectionMode.Aggressive, true, true); // trả bộ nhớ về Windows
            }),
            new Separator(), uninstall);
        // Danh sách có thể tới hàng trăm nghìn file: đóng menu mà không xóa thì trả bộ nhớ ngay.
        menu.Closed += async (_, _) =>
        {
            await Task.Delay(500); // nút Xóa hẳn chạy sau khi menu đóng
            if (!CleanButton.IsEnabled) return; // đang xóa
            junk = null!;
            GC.Collect(2, GCCollectionMode.Aggressive, true, true); // trả bộ nhớ về Windows
        };
    }

    async void Island_RightClick(object s, MouseButtonEventArgs e)
    {
        MenuItem Toggle(string text, Func<bool> get, Action<bool> set)
        {
            var m = new MenuItem { Header = text, IsCheckable = true, IsChecked = get(), StaysOpenOnClick = true };
            m.Click += (_, _) => { set(m.IsChecked); SaveConfig(); };
            return m;
        }
        // Trạng thái do Windows giữ, không nằm trong config.json.
        var autostart = new MenuItem
        {
            Header = T("Tự chạy cùng Windows", "Start with Windows"),
            IsCheckable = true, IsChecked = await Autostart.IsEnabledAsync(), StaysOpenOnClick = true,
        };
        autostart.Click += async (_, _) =>
        {
            await Autostart.SetAsync(autostart.IsChecked);
            bool now = await Autostart.IsEnabledAsync();
            if (autostart.IsChecked && !now) // đã tắt trong Task Manager thì app không được tự bật lại
                MessageBox.Show(T("Windows đang chặn. Hãy bật app này trong Settings > Apps > Startup.",
                    "Windows is blocking this. Turn on this app in Settings > Apps > Startup."), App.DisplayName);
            autostart.IsChecked = now;
        };
        var info = Assembly.GetExecutingAssembly();
        var version = info.GetName().Version!.ToString(3);
        var author = info.GetCustomAttribute<AssemblyCompanyAttribute>()!.Company;
        var background = Entry(T("Ảnh nền cho thanh…", "Bar background picture…"), ChooseBackground);
        var noBackground = Entry(T("Bỏ ảnh nền, dùng kính", "Remove picture, use glass"), RemoveBackground);
        noBackground.IsEnabled = _config.BackgroundImage != "";
        OpenMenu(s,
            Toggle(T("Tốc độ download", "Download speed"), () => _config.ShowDownload, v => _config.ShowDownload = v),
            Toggle(T("Tốc độ upload", "Upload speed"), () => _config.ShowUpload, v => _config.ShowUpload = v),
            Toggle(T("Tổng download hôm nay", "Downloaded today"), () => _config.ShowDailyDownload, v => _config.ShowDailyDownload = v),
            new Separator(),
            autostart,
            background, noBackground,
            Entry(T("Thêm nhóm…", "Add group…"), AddGroup), // còn lối thêm khi đã xóa hết nhóm
            Entry(T("Mở file cấu hình", "Open config file"), () => { if (!File.Exists(ConfigPath)) SaveConfig(); Launch(ConfigPath, ""); }),
            Entry(T("Tải lại cấu hình", "Reload config"), LoadConfig),
            new Separator(),
            new MenuItem { Header = $"{App.DisplayName} {version} · {author}", IsEnabled = false },
            Entry(T("Thoát, trả lại taskbar gốc", "Exit and restore Windows taskbar"), Close));
    }

    static MenuItem Entry(string text, Action action)
    {
        // Dấu "_" trong tên app là ký tự thường, không phải phím tắt.
        var m = new MenuItem { Header = text.Replace("_", "__") };
        m.Click += (_, _) => action();
        return m;
    }

    ContextMenu OpenMenu(object target, params object[] items)
    {
        var menu = new ContextMenu { PlacementTarget = (UIElement)target, Placement = System.Windows.Controls.Primitives.PlacementMode.Top,
            FontFamily = FontFamily, FontSize = FontSize }; // không lấy theo font icon của nút
        foreach (var i in items) menu.Items.Add(i);
        // Thanh phải nhận focus tạm thời thì bấm ra ngoài menu mới tự đóng.
        Native.SetForegroundWindow(_hwnd);
        menu.Closed += (_, _) => { if (Native.GetForegroundWindow() == _hwnd) Native.SetForegroundWindow(_foreground); };
        menu.IsOpen = true;
        // Windows có thể từ chối trao focus (khi người dùng đang gõ ở cửa sổ khác),
        // nên tự kiểm tra: bấm chuột ra ngoài thanh thì đóng menu.
        var watch = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(30) };
        watch.Tick += (_, _) => { if (ClickedOutside()) menu.IsOpen = false; };
        menu.Closed += (_, _) => watch.Stop();
        ClickedOutside(); // bỏ qua cú bấm xảy ra trước khi menu mở
        watch.Start();
        return menu;
    }

    static bool ClickedOutside()
    {
        // Bit cao: đang nhấn. Bit thấp: đã nhấn kể từ lần hỏi trước.
        bool pressed = (Native.GetAsyncKeyState(1) | Native.GetAsyncKeyState(2)) != 0;
        if (!pressed || !Native.GetCursorPos(out var p)) return false;
        Native.GetWindowThreadProcessId(Native.WindowFromPoint(p), out uint pid);
        return pid != Environment.ProcessId;
    }

    // ---------- Cấu hình ----------

    void LoadConfig()
    {
        try { _config = Config.Load(ConfigPath); }
        catch (IOException e) { MessageBox.Show(T("Không đọc được config.json:\n", "Cannot read config.json:\n") + e.Message, App.DisplayName); return; }
        ApplyLanguage();
    }

    /// <summary>Tên 3 nhóm mẫu được dịch khi hiển thị; tên do người dùng đặt thì giữ nguyên.</summary>
    string GroupName(AppGroup g) => g.Name switch
    {
        "Công việc" => T(g.Name, "Work"),
        "Học" => T(g.Name, "Study"),
        "Giải trí" => T(g.Name, "Leisure"),
        _ => g.Name,
    };

    void ApplyLanguage()
    {
        void Tip(FrameworkElement e, string vi, string en) => SetTip(e, T(vi, en));
        Tip(StartButton, "Start", "Start");
        Tip(SearchButton, "Tìm kiếm", "Search");
        ShowDrives();
        Tip(RecycleBinButton, "Thùng rác. Chuột phải: dọn sạch", "Recycle Bin. Right-click: empty");
        Tip(PrevButton, "Bài trước", "Previous track");
        Tip(PlayButton, "Phát / dừng", "Play / pause");
        Tip(NextButton, "Bài sau", "Next track");
        CpuRam.ToolTip = T("CPU và RAM đang dùng", "CPU and RAM usage");
        NetRate.ToolTip = T("Tốc độ mạng: ↑ upload, ↓ download", "Network speed: ↑ upload, ↓ download");
        NetDay.ToolTip = T("Tổng download hôm nay, tính trong lúc thanh này đang chạy", "Downloaded today, counted while this bar is running");
        Tip(BatteryButton, "Pin. Bấm: mở cài đặt nhanh", "Battery. Click: open quick settings");
        Tip(LocalButton, "Ngày giờ hiện tại và múi giờ. Bấm: xem giờ UTC", "Local date, time and zone. Click: show UTC time");
        Tip(UpdateButton, "Cập nhật app", "Update app");
        Tip(CleanButton, "Dọn rác: %TEMP%, cache của Windows, gỡ phần mềm", "Clean up: %TEMP%, Windows cache, uninstall apps");
        LanguageButton.Content = T("VI", "EN");
        Tip(LanguageButton, "Ngôn ngữ của thanh. Bấm: đổi sang tiếng Anh", "Bar language. Click: switch to Vietnamese");
        Tip(TrayButton, "Icon ẩn. Chuột phải: hiện tạm taskbar gốc", "Hidden icons. Right-click: show the Windows taskbar briefly");
        ShowClocks();

        Groups.Children.Clear();
        foreach (var g in _config.Groups)
        {
            var b = new Button { Style = (Style)FindResource("Btn"), Content = new TextBlock { Text = GroupName(g) }, Tag = g };
            b.Click += Group_Click;
            b.MouseRightButtonUp += Group_RightClick;
            Groups.Children.Add(b);
        }
        GroupSep.Visibility = Show(_config.Groups.Count > 0);
    }

    void SaveConfig()
    {
        try { _config.Save(ConfigPath); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            MessageBox.Show(T("Không lưu được config.json:\n", "Cannot save config.json:\n") + e.Message, App.DisplayName);
        }
    }

    void Launch(string path, string arguments)
    {
        try { Process.Start(new ProcessStartInfo(path, arguments) { UseShellExecute = true })?.Dispose(); }
        catch (Exception e) when (e is Win32Exception or FileNotFoundException)
        {
            MessageBox.Show($"{T("Không mở được:", "Cannot open:")}\n{path}\n\n{e.Message}", App.DisplayName);
        }
    }
}
