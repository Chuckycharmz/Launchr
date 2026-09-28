using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace Launchr.ViewModels;

public sealed class SectionItem(string id, string icon, bool hasCount = true) : INotifyPropertyChanged
{
    private int count;
    private bool isSelected;
    private bool isVisible = true;
    private string title = "";
    private string subtitle = "";

    public event PropertyChangedEventHandler? PropertyChanged;
    public string Id { get; } = id;
    public string Icon { get; } = icon;
    public bool HasCount { get; } = hasCount;
    public string Title { get => title; set { if (title == value) return; title = value; Changed(); } }
    public string Subtitle { get => subtitle; set { if (subtitle == value) return; subtitle = value; Changed(); } }
    public int Count { get => count; set { if (count == value) return; count = value; Changed(); } }
    public bool IsSelected { get => isSelected; set { if (isSelected == value) return; isSelected = value; Changed(); } }
    public bool IsVisible { get => isVisible; set { if (isVisible == value) return; isVisible = value; Changed(); } }

    private void Changed([CallerMemberName] string? property = null) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(property));
}
