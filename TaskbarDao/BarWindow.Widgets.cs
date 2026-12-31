using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using TaskbarDao.Services;

namespace TaskbarDao;

/// <summary>Phần tiện ích: đồng hồ, thông số máy, âm lượng, nhạc, nhóm app và các menu.</summary>
public partial class BarWindow
{
    const ushort VkWin = 0x5B, VkS = 0x53, VkA = 0x41, VkN = 0x4E;

    static readonly string ConfigPath = Path.Combine(AppContext.BaseDirectory, "config.json");
    static readonly string TrafficPath = Path.Combine(AppContext.BaseDirectory, "traffic.json");
    static readonly bool IsWindows11 = Environment.OSVersion.Version.Build >= 22000;

    readonly SystemStats _stats = new();
    readonly Media _media = new();
    readonly DailyTraffic _traffic = new(TrafficPath, DateOnly.FromDateTime(DateTime.Now));
    Config _config = new();
    (int, int)? _shownDesktops;

    static Brush Accent => SystemColors.AccentColorLight2Brush;

    async void StartWidgets()
    {
        Logo.Fill = Accent;
        LoadConfig();
        for (int tick = 0; ; tick++)
        {
            // Đo ở luồng phụ để thanh không bị khựng.
            var (sample, volume) = await Task.Run(() => (_stats.Sample(), Volume.Get()));
            _traffic.Add(sample.DownBytes, DateOnly.FromDateTime(DateTime.Now));
            if (tick % 60 == 59) _traffic.Save();

            CpuRam.Text = $"CPU {sample.CpuPercent:0}%\nRAM {sample.RamPercent:0}%";
            ShowNetwork(sample);
            ShowVolume(volume);
            ShowBattery();
            ShowClocks();
            ShowDesktops();
            ShowMedia(await _media.GetAsync());

            await Task.Delay(1000 - DateTime.Now.Millisecond); // khớp đầu giây để đồng hồ không trễ
        }
    }

    // ---------- Hiển thị ----------

    void ShowNetwork(StatsSample s)
    {
        var lines = new List<string>();
        if (_config.ShowDownload) lines.Add("↓ " + SystemStats.FormatRate(s.DownBytesPerSec));
        if (_config.ShowUpload) lines.Add("↑ " + SystemStats.FormatRate(s.UpBytesPerSec));
        NetRate.Text = string.Join("\n", lines);
        NetRate.Visibility = Show(lines.Count > 0);
        NetDay.Text = "Hôm nay\n" + DailyTraffic.Format(_traffic.Bytes);
        NetDay.Visibility = Show(_config.ShowDailyDownload);
    }

    void ShowVolume((int Percent, bool Muted)? v)
    {
        VolumeGlyph.Text = v is null or { Muted: true } ? "\uE74F" : "\uE767";
        VolumeText.Text = v is { } x ? x.Percent.ToString() : "–";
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
        var utc = DateTime.UtcNow;
        var ship = ShipClock.ShipTime(utc, _config.ShipOffsetMinutes);
        UtcTime.Text = "UTC " + utc.ToString("HH:mm", c);
        UtcDate.Text = utc.ToString("dd/MM/yyyy", c);
        ShipTime.Text = "Tàu " + ship.ToString("HH:mm", c);
        ShipDate.Text = ship.ToString("dd/MM", c) + " · " + ShipClock.OffsetLabel(_config.ShipOffsetMinutes);
        // Ngày tàu khác ngày UTC thì tô màu cho dễ thấy.
        ShipDate.Foreground = ship.Date != utc.Date ? Accent : (Brush)FindResource("Muted");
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
    void Search_Click(object s, RoutedEventArgs e) => Native.PressKeys(VkWin, VkS);
    void QuickSettings_Click(object s, RoutedEventArgs e) => Native.PressKeys(VkWin, VkA);
    // Windows 10 gộp thông báo vào Win+A.
    void Utc_Click(object s, RoutedEventArgs e) => Native.PressKeys(VkWin, IsWindows11 ? VkN : VkA);
    void Tray_Click(object s, RoutedEventArgs e) => PeekTray();

    async void Media_Click(object s, RoutedEventArgs e)
    {
        await _media.SendAsync((string)((Button)s).Tag);
        await Task.Delay(200); // chờ app nhạc cập nhật trạng thái
        ShowMedia(await _media.GetAsync());
    }

    void Volume_Click(object s, RoutedEventArgs e) { Volume.ToggleMute(); ShowVolume(Volume.Get()); }
    void Volume_Wheel(object s, MouseWheelEventArgs e) { Volume.Change(e.Delta > 0 ? 2 : -2); ShowVolume(Volume.Get()); }

    void Windows_Wheel(object s, MouseWheelEventArgs e) =>
        WindowScroll.ScrollToHorizontalOffset(WindowScroll.HorizontalOffset - e.Delta / 2.0);

    void Window_Click(object s, RoutedEventArgs e) => WindowList.Toggle(Item(s).Handle, _foreground);

    static WindowItem Item(object s) => (WindowItem)((FrameworkElement)s).DataContext;

    // ---------- Menu ----------

    void Window_RightClick(object s, MouseButtonEventArgs e)
    {
        e.Handled = true;
        var item = Item(s);
        var path = WindowList.GetLaunchPath(item.Handle);
        var pin = new MenuItem { Header = "Ghim vào nhóm", IsEnabled = path != null && _config.Groups.Count > 0 };
        foreach (var g in _config.Groups)
            pin.Items.Add(Entry(g.Name, () =>
            {
                if (g.Apps.Any(a => string.Equals(a.Path, path, StringComparison.OrdinalIgnoreCase))) return;
                g.Apps.Add(new PinnedApp { Name = AppName(path!, item.Title), Path = path! });
                SaveConfig();
            }));
        OpenMenu(s, pin, new Separator(), Entry("Đóng cửa sổ", () => WindowList.Close(item.Handle)));
    }

    static string AppName(string path, string title)
    {
        if (!path.StartsWith("shell:"))
        {
            var d = FileVersionInfo.GetVersionInfo(path).FileDescription;
            return string.IsNullOrWhiteSpace(d) ? Path.GetFileNameWithoutExtension(path) : d;
        }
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
            items.Add(new MenuItem { Header = "Nhóm trống. Chuột phải vào app đang mở để ghim.", IsEnabled = false });
        else
        {
            var unpin = new MenuItem { Header = "Bỏ ghim" };
            foreach (var app in g.Apps) unpin.Items.Add(Entry(app.Name, () => { g.Apps.Remove(app); SaveConfig(); }));
            items.Add(new Separator());
            items.Add(unpin);
        }
        OpenMenu(s, [.. items]);
    }

    void Ship_Click(object s, RoutedEventArgs e)
    {
        var label = new MenuItem { Header = "", IsEnabled = false };
        void UpdateLabel() => label.Header = "Giờ tàu: " + ShipClock.OffsetLabel(_config.ShipOffsetMinutes);
        MenuItem Shift(string text, int minutes)
        {
            var m = Entry(text, () =>
            {
                _config.ShipOffsetMinutes = ShipClock.Clamp(_config.ShipOffsetMinutes + minutes);
                SaveConfig();
                UpdateLabel();
                ShowClocks();
            });
            m.StaysOpenOnClick = true; // bấm nhiều lần liên tiếp được
            return m;
        }
        UpdateLabel();
        OpenMenu(s, label, new Separator(),
            Shift("Tiến 1 giờ (đi về phía đông)", 60), Shift("Lùi 1 giờ (đi về phía tây)", -60),
            Shift("Tiến 30 phút", ShipClock.Step), Shift("Lùi 30 phút", -ShipClock.Step));
    }

    void Island_RightClick(object s, MouseButtonEventArgs e)
    {
        MenuItem Toggle(string text, Func<bool> get, Action<bool> set)
        {
            var m = new MenuItem { Header = text, IsCheckable = true, IsChecked = get(), StaysOpenOnClick = true };
            m.Click += (_, _) => { set(m.IsChecked); SaveConfig(); };
            return m;
        }
        var info = Assembly.GetExecutingAssembly();
        var version = info.GetName().Version!.ToString(3);
        var author = info.GetCustomAttribute<AssemblyCompanyAttribute>()!.Company;
        OpenMenu(s,
            Toggle("Tốc độ download", () => _config.ShowDownload, v => _config.ShowDownload = v),
            Toggle("Tốc độ upload", () => _config.ShowUpload, v => _config.ShowUpload = v),
            Toggle("Tổng download hôm nay", () => _config.ShowDailyDownload, v => _config.ShowDailyDownload = v),
            new Separator(),
            Entry("Mở file cấu hình", () => { if (!File.Exists(ConfigPath)) SaveConfig(); Launch(ConfigPath, ""); }),
            Entry("Tải lại cấu hình", LoadConfig),
            new Separator(),
            new MenuItem { Header = $"TaskbarDao {version} · {author}", IsEnabled = false },
            Entry("Thoát, trả lại taskbar gốc", Close));
    }

    static MenuItem Entry(string text, Action action)
    {
        // Dấu "_" trong tên app là ký tự thường, không phải phím tắt.
        var m = new MenuItem { Header = text.Replace("_", "__") };
        m.Click += (_, _) => action();
        return m;
    }

    void OpenMenu(object target, params object[] items)
    {
        var menu = new ContextMenu { PlacementTarget = (UIElement)target, Placement = System.Windows.Controls.Primitives.PlacementMode.Top };
        foreach (var i in items) menu.Items.Add(i);
        // Thanh phải nhận focus tạm thời thì bấm ra ngoài menu mới tự đóng.
        Native.SetForegroundWindow(_hwnd);
        menu.Closed += (_, _) => { if (Native.GetForegroundWindow() == _hwnd) Native.SetForegroundWindow(_foreground); };
        menu.IsOpen = true;
    }

    // ---------- Cấu hình ----------

    void LoadConfig()
    {
        try { _config = Config.Load(ConfigPath); }
        catch (IOException e) { MessageBox.Show("Không đọc được config.json:\n" + e.Message, "TaskbarDao"); return; }
        Groups.Children.Clear();
        foreach (var g in _config.Groups)
        {
            var b = new Button { Style = (Style)FindResource("Btn"), Content = new TextBlock { Text = g.Name }, Tag = g };
            b.Click += Group_Click;
            Groups.Children.Add(b);
        }
        GroupSep.Visibility = Show(_config.Groups.Count > 0);
    }

    void SaveConfig()
    {
        try { _config.Save(ConfigPath); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            MessageBox.Show("Không lưu được config.json:\n" + e.Message, "TaskbarDao");
        }
    }

    static void Launch(string path, string arguments)
    {
        try { Process.Start(new ProcessStartInfo(path, arguments) { UseShellExecute = true })?.Dispose(); }
        catch (Exception e) when (e is Win32Exception or FileNotFoundException)
        {
            MessageBox.Show($"Không mở được:\n{path}\n\n{e.Message}", "TaskbarDao");
        }
    }
}
