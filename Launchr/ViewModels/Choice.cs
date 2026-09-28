using System.ComponentModel;

namespace Launchr.ViewModels;

// Option de liste déroulante : l'identifiant reste stable quand la langue change.
public sealed class Choice(string id) : INotifyPropertyChanged
{
    private string label = id;

    public event PropertyChangedEventHandler? PropertyChanged;
    public string Id { get; } = id;
    public string Label { get => label; set { if (label == value) return; label = value; PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Label))); } }

    public override string ToString() => Label;
}
