using System.ComponentModel;
using System.Windows.Media;

namespace TaskbarDao;

/// <summary>Một nút cửa sổ trên đảo giữa.</summary>
public sealed class WindowItem(IntPtr handle, ImageSource? icon) : INotifyPropertyChanged
{
    public IntPtr Handle { get; } = handle;
    public ImageSource? Icon { get; } = icon;

    string _title = "";
    public string Title { get => _title; set { if (_title != value) { _title = value; Changed(nameof(Title)); } } }

    bool _isActive;
    public bool IsActive { get => _isActive; set { if (_isActive != value) { _isActive = value; Changed(nameof(IsActive)); } } }

    public event PropertyChangedEventHandler? PropertyChanged;
    void Changed(string name) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
