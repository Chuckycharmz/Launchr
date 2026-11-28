using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Text.Json.Serialization;

namespace Launchr.Core;

public sealed class LibraryEntry : INotifyPropertyChanged
{
    public const string ManualSource = "manual";

    private string name = "";
    private string kind = "Application";
    private string? imagePath;
    private string? customImagePath;
    private bool isFavorite;
    private DateTime? lastLaunched;
    private string? customName;

    public event PropertyChangedEventHandler? PropertyChanged;

    public string Id { get; set; } = "";
    public string Name { get => name; set { if (Set(ref name, value)) Raise(nameof(DisplayName)); } }
    public string Source { get; set; } = "";
    public string Kind { get => kind; set { if (Set(ref kind, value)) Raise(nameof(IsGame)); } }
    public string LaunchType { get; set; } = "file";
    public string Target { get; set; } = "";
    // Uniquement pour les ajouts manuels .exe ; null conserve le comportement d'origine.
    public string? Arguments { get; set; }
    public string? WorkingDirectory { get; set; }
    public string? ImagePath { get => imagePath; set { if (Set(ref imagePath, value)) Raise(nameof(ArtworkPath)); } }
    public string? CustomImagePath { get => customImagePath; set { if (Set(ref customImagePath, value)) Raise(nameof(ArtworkPath)); } }
    public bool IsManual { get; set; }
    public bool IsFavorite { get => isFavorite; set => Set(ref isFavorite, value); }
    public DateTime? LastLaunched { get => lastLaunched; set => Set(ref lastLaunched, value); }
    public string? CustomName { get => customName; set { if (Set(ref customName, value)) Raise(nameof(DisplayName)); } }
    [JsonIgnore] public string? IconPath { get; set; }
    [JsonIgnore] public string DisplayName => string.IsNullOrWhiteSpace(CustomName) ? Name : CustomName;
    [JsonIgnore] public string? ArtworkPath => CustomImagePath ?? ImagePath;
    [JsonIgnore] public bool IsGame => Kind == "Jeu";

    private bool Set<T>(ref T field, T value, [CallerMemberName] string? property = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return false;
        field = value;
        Raise(property);
        return true;
    }

    private void Raise(string? property) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(property));
}

public sealed class EntryPreferences
{
    public bool IsFavorite { get; set; }
    public DateTime? LastLaunched { get; set; }
    public string? CustomName { get; set; }
    // Image choisie par l'utilisateur ; la jaquette détectée n'est jamais enregistrée ici.
    public string? ImagePath { get; set; }

    public static EntryPreferences From(LibraryEntry entry) => new()
    {
        IsFavorite = entry.IsFavorite,
        LastLaunched = entry.LastLaunched,
        CustomName = entry.CustomName,
        ImagePath = entry.CustomImagePath
    };

    public void ApplyTo(LibraryEntry entry)
    {
        entry.IsFavorite = IsFavorite;
        entry.LastLaunched = LastLaunched;
        entry.CustomName = CustomName;
        if (!string.IsNullOrWhiteSpace(ImagePath)) entry.CustomImagePath = ImagePath;
    }
}

public sealed class LibraryData
{
    public List<LibraryEntry> Manual { get; set; } = [];
    public Dictionary<string, EntryPreferences> Preferences { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public string View { get; set; } = "Grille";
    public bool ShowGames { get; set; } = true;
    public bool ShowApps { get; set; } = true;
    // null : aucun choix enregistré, la langue de Windows s'applique.
    public string? Language { get; set; }
}