using System.ComponentModel;
using System.Windows.Media;

namespace TaskbarDao;

/// <summary>Một nút cửa sổ trên đảo giữa.</summary>
public sealed class WindowItem(IntPtr handle) : INotifyPropertyChanged
{
    public IntPtr Handle { get; } = handle;

    /// <summary>Icon gốc (HICON) lần lấy gần nhất, để biết app có đổi icon không.</summary>
    public IntPtr IconHandle { get; set; }

    ImageSource? _icon;
    public ImageSource? Icon { get => _icon; set { if (_icon != value) { _icon = value; Changed(nameof(Icon)); } } }

    string _title = "";
    public string Title { get => _title; set { if (_title != value) { _title = value; Changed(nameof(Title)); } } }

    bool _isActive;
    public bool IsActive { get => _isActive; set { if (_isActive != value) { _isActive = value; Changed(nameof(IsActive)); } } }

    public event PropertyChangedEventHandler? PropertyChanged;
    void Changed(string name) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
