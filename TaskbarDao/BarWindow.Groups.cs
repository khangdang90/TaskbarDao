using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using TaskbarDao.Services;

namespace TaskbarDao;

/// <summary>Sửa nhóm app bằng chuột phải: đổi tên, thêm, xóa, chuyển chỗ.</summary>
public partial class BarWindow
{
    void Group_RightClick(object s, MouseButtonEventArgs e)
    {
        e.Handled = true; // không mở thêm menu của đảo
        var g = (AppGroup)((Button)s).Tag;
        int i = _config.Groups.IndexOf(g);
        var left = Entry(T("Chuyển sang trái", "Move left"), () => MoveGroup(g, -1));
        var right = Entry(T("Chuyển sang phải", "Move right"), () => MoveGroup(g, 1));
        left.IsEnabled = i > 0;
        right.IsEnabled = i < _config.Groups.Count - 1;
        OpenMenu(s,
            Entry(T("Ghim file hoặc shortcut…", "Pin a file or shortcut…"), () => PinFile(g)),
            Entry(T("Đổi tên…", "Rename…"), () => RenameGroup(g)),
            Entry(T("Thêm nhóm…", "Add group…"), AddGroup),
            new Separator(), left, right, new Separator(),
            Entry(T("Xóa nhóm", "Delete group"), () => DeleteGroup(g)));
    }

    /// <summary>Ghim thứ không có cửa sổ riêng để bấm chuột phải, ví dụ shortcut mở một trang web.</summary>
    void PinFile(AppGroup g)
    {
        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Title = T("Chọn file hoặc shortcut để ghim", "Choose a file or shortcut to pin"),
            InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
            DereferenceLinks = false, // giữ chính shortcut, vì nó có icon và tham số riêng
        };
        if (dialog.ShowDialog(this) == true)
            PinTo(g, dialog.FileName, System.IO.Path.GetFileNameWithoutExtension(dialog.FileName));
    }

    void RenameGroup(AppGroup g)
    {
        var name = AskName(T("Đổi tên nhóm", "Rename group"), GroupName(g));
        if (name == null || name == GroupName(g)) return; // giữ nguyên thì nhóm mẫu vẫn đổi theo VI/EN
        g.Name = name;
        GroupsChanged();
    }

    void AddGroup()
    {
        var name = AskName(T("Thêm nhóm", "Add group"), "");
        if (name == null) return;
        _config.Groups.Add(new AppGroup { Name = name });
        GroupsChanged();
    }

    void MoveGroup(AppGroup g, int step)
    {
        int i = _config.Groups.IndexOf(g);
        _config.Groups.RemoveAt(i);
        _config.Groups.Insert(i + step, g);
        GroupsChanged();
    }

    void DeleteGroup(AppGroup g)
    {
        // Nhóm trống thì xóa luôn; có app ghim thì hỏi lại.
        if (g.Apps.Count > 0 && MessageBox.Show(this,
                T($"Xóa nhóm \"{GroupName(g)}\" cùng {g.Apps.Count} app đã ghim?\nApp trên máy không bị gỡ.",
                  $"Delete group \"{GroupName(g)}\" and its {g.Apps.Count} pinned app(s)?\nThe apps stay installed."),
                App.DisplayName, MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes) return;
        _config.Groups.Remove(g);
        GroupsChanged();
    }

    void GroupsChanged() { SaveConfig(); ApplyLanguage(); }

    /// <summary>Hộp nhập tên. Trả về null nếu bấm Hủy.</summary>
    string? AskName(string title, string current)
    {
        var box = new TextBox { Text = current, MaxLength = 30, Width = 260 };
        var ok = new Button { Content = "OK", IsDefault = true, MinWidth = 80, IsEnabled = current.Length > 0 };
        var cancel = new Button { Content = T("Hủy", "Cancel"), IsCancel = true, MinWidth = 80, Margin = new Thickness(8, 0, 0, 0) };
        box.TextChanged += (_, _) => ok.IsEnabled = box.Text.Trim().Length > 0;
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 14, 0, 0) };
        buttons.Children.Add(ok);
        buttons.Children.Add(cancel);
        var panel = new StackPanel { Margin = new Thickness(16) };
        panel.Children.Add(box);
        panel.Children.Add(buttons);
        var dialog = new Window
        {
            Title = title, Content = panel, Owner = this, Topmost = true, ShowInTaskbar = false,
            SizeToContent = SizeToContent.WidthAndHeight, ResizeMode = ResizeMode.NoResize,
            WindowStartupLocation = WindowStartupLocation.CenterScreen, FontFamily = FontFamily,
        };
        ok.Click += (_, _) => dialog.DialogResult = true;
        dialog.ContentRendered += (_, _) =>
        {
            Native.SetForegroundWindow(new WindowInteropHelper(dialog).Handle); // để gõ được ngay
            box.Focus();
            box.SelectAll();
        };
        return dialog.ShowDialog() == true ? box.Text.Trim() : null;
    }
}
