using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;
using Launchr.Core;

namespace Launchr.Views;

public partial class EntryDialog : Window
{
    private readonly LibraryEntry? entry;
    private bool confirmRemove;

    public string EntryName => NameBox.Text.Trim();
    public string TargetPath => PathBox.Text;
    public string EntryKind => GameKind.IsChecked == true ? "Jeu" : "Application";
    public string? NewImagePath { get; private set; }
    public bool ClearImage { get; private set; }
    public bool RemoveRequested { get; private set; }
    public bool HasLaunchOptions => LaunchOptions.Visibility == Visibility.Visible;
    public string? LaunchArguments => HasLaunchOptions && !string.IsNullOrWhiteSpace(ArgumentsBox.Text) ? ArgumentsBox.Text.Trim() : null;
    public string? WorkingFolder => HasLaunchOptions && !string.IsNullOrWhiteSpace(WorkingDirectoryBox.Text) ? WorkingDirectoryBox.Text.Trim() : null;

    public EntryDialog(LibraryEntry? entry, bool allowGames = true, bool allowApps = true)
    {
        InitializeComponent();
        WindowTheme.Apply(this);
        this.entry = entry;
        GameKind.IsEnabled = allowGames;
        AppKind.IsEnabled = allowApps;
        GameKind.IsChecked = allowGames;
        AppKind.IsChecked = !allowGames;
        if (entry is null)
        {
            Title = Heading.Text = Loc.Get((allowGames, allowApps) switch { (true, false) => "Add.Game", (false, true) => "Add.App", _ => "Add.Both" });
            RemoveButton.Visibility = Visibility.Collapsed;
            Loaded += (_, _) => BrowseButton.Focus();
        }
        else
        {
            Title = Loc.Format("Dialog.EditTitle", entry.DisplayName);
            Heading.Text = entry.DisplayName;
            SubHeading.Text = entry.IsManual ? Loc.Get("Dialog.ManualHint") : Loc.Format("Dialog.DetectedHint", entry.Source);
            HeadingIcon.Icon = (Geometry)FindResource("Icon.Pencil");
            SaveButton.Content = Loc.Get("Dialog.Save");
            NameBox.Text = entry.DisplayName;
            PathBox.Text = entry.LaunchType switch
            {
                "app" => Loc.Format("Dialog.WindowsApp", entry.Target),
                "steam" => Loc.Format("Dialog.SteamGame", entry.Target),
                "epic" => "Epic Games · " + entry.Target.Split(':')[^1],
                "battlenet" => "Battle.net · " + entry.Target,
                _ => entry.Target
            };
            GameKind.IsChecked = entry.IsGame;
            AppKind.IsChecked = !entry.IsGame;
            GameKind.IsEnabled = entry.IsManual && allowGames;
            AppKind.IsEnabled = entry.IsManual && allowApps;
            BrowseButton.Visibility = Visibility.Collapsed;
            PathHint.Text = Loc.Get(entry.IsManual ? "Dialog.ManualTargetHint" : "Dialog.DetectedTargetHint");
            RemoveButton.Visibility = entry.IsManual ? Visibility.Visible : Visibility.Collapsed;
            if (entry.IsManual && entry.LaunchType == "file")
            {
                ArgumentsBox.Text = entry.Arguments ?? "";
                WorkingDirectoryBox.Text = entry.WorkingDirectory ?? "";
                LaunchOptions.Visibility = Visibility.Visible;
            }
            Loaded += (_, _) => { NameBox.Focus(); NameBox.SelectAll(); };
        }
        UpdatePreview();
    }

    private string? CurrentImage => NewImagePath ?? (ClearImage ? entry?.ImagePath : entry?.ArtworkPath);
    private bool HasCustomImage => NewImagePath is not null || (!ClearImage && entry?.CustomImagePath is not null);

    private void UpdatePreview()
    {
        Brush? brush = null;
        try
        {
            var path = CurrentImage;
            if (path is not null && ArtworkLoader.LoadPicture(path, 160) is { } picture)
            {
                var image = new ImageBrush(picture) { Stretch = Stretch.UniformToFill };
                image.Freeze();
                brush = image;
            }
        }
        catch (Exception ex) when (ex is IOException or NotSupportedException or UnauthorizedAccessException or InvalidOperationException) { }
        Preview.Background = brush;
        PreviewPlaceholder.Visibility = brush is null ? Visibility.Visible : Visibility.Collapsed;
        ImageName.Text = NewImagePath is not null ? Path.GetFileName(NewImagePath)
            : Loc.Get(HasCustomImage ? "Dialog.CustomImage" : brush is not null ? "Dialog.DetectedImage" : "Dialog.NoImage");
        ClearImageButton.Visibility = HasCustomImage ? Visibility.Visible : Visibility.Collapsed;
    }

    private void BrowseFile(object sender, RoutedEventArgs args)
    {
        var picker = new OpenFileDialog { Title = Loc.Get("Dialog.PickTarget"), Filter = Loc.Get("Dialog.TargetFilter"), CheckFileExists = true, DereferenceLinks = false };
        if (picker.ShowDialog(this) != true) return;
        PathBox.Text = picker.FileName;
        // Les raccourcis .lnk conservent leurs propres arguments : options réservées aux .exe.
        LaunchOptions.Visibility = IsExecutable(picker.FileName) ? Visibility.Visible : Visibility.Collapsed;
        if (string.IsNullOrWhiteSpace(NameBox.Text)) NameBox.Text = Path.GetFileNameWithoutExtension(picker.FileName);
        HideError();
        NameBox.Focus();
        NameBox.SelectAll();
    }

    private static bool IsExecutable(string path) => path.EndsWith(".exe", StringComparison.OrdinalIgnoreCase);

    private void BrowseFolder(object sender, RoutedEventArgs args)
    {
        var picker = new OpenFolderDialog { Title = Loc.Get("Dialog.PickFolder") };
        var current = WorkingDirectoryBox.Text.Trim();
        if (Directory.Exists(current)) picker.InitialDirectory = current;
        else if (Path.GetDirectoryName(TargetPath) is { } folder && Directory.Exists(folder)) picker.InitialDirectory = folder;
        if (picker.ShowDialog(this) != true) return;
        WorkingDirectoryBox.Text = picker.FolderName;
    }

    private void BrowseImage(object sender, RoutedEventArgs args)
    {
        var picker = new OpenFileDialog { Title = Loc.Get("Dialog.PickImage"), Filter = Loc.Get("Dialog.ImageFilter"), CheckFileExists = true };
        if (picker.ShowDialog(this) != true) return;
        NewImagePath = picker.FileName;
        ClearImage = false;
        UpdatePreview();
    }

    private void ResetImage(object sender, RoutedEventArgs args)
    {
        NewImagePath = null;
        ClearImage = true;
        UpdatePreview();
    }

    private void NameBox_TextChanged(object sender, TextChangedEventArgs args) => HideError();

    private void Save(object sender, RoutedEventArgs args)
    {
        if (entry is null && string.IsNullOrWhiteSpace(TargetPath)) { ShowError(Loc.Get("Dialog.ErrorNoTarget")); return; }
        if (entry is null && (!File.Exists(TargetPath) || !(TargetPath.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) || TargetPath.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase))))
        {
            ShowError(Loc.Get("Dialog.ErrorBadTarget"));
            return;
        }
        if (EntryName.Length == 0) { ShowError(Loc.Get("Dialog.ErrorNoName")); NameBox.Focus(); return; }
        if (HasLaunchOptions && ArgumentsBox.Text.IndexOfAny(['\r', '\n']) >= 0) { ShowError(Loc.Get("Dialog.ErrorBadArguments")); ArgumentsBox.Focus(); return; }
        if (WorkingFolder is { } folder && (!Path.IsPathFullyQualified(folder) || !Directory.Exists(folder))) { ShowError(Loc.Get("Dialog.ErrorBadFolder")); WorkingDirectoryBox.Focus(); return; }
        DialogResult = true;
    }

    private void Remove(object sender, RoutedEventArgs args)
    {
        if (!confirmRemove)
        {
            confirmRemove = true;
            RemoveButton.Content = Loc.Get("Dialog.ConfirmRemove");
            ShowError(Loc.Get("Dialog.RemoveWarning"));
            return;
        }
        RemoveRequested = true;
        DialogResult = true;
    }

    private void ShowError(string message)
    {
        ErrorText.Text = message;
        ErrorBanner.Visibility = Visibility.Visible;
    }

    private void HideError()
    {
        if (confirmRemove) return;
        ErrorBanner.Visibility = Visibility.Collapsed;
    }
}
