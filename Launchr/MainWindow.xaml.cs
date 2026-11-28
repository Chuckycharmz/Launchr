using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Launchr.Core;
using Launchr.ViewModels;
using Launchr.Views;

namespace Launchr;

public partial class MainWindow : Window
{
    private const double CompactWidth = 1080;
    private readonly MainViewModel model;

    public MainWindow()
    {
        InitializeComponent();
        WindowTheme.Apply(this);
        model = new MainViewModel();
        DataContext = model;
        model.EditRequested += Edit;
        model.SectionChanged += AnimatePage;
        SizeChanged += (_, _) => model.IsCompact = ActualWidth < CompactWidth;
        InputBindings.Add(new KeyBinding(new RelayCommand(_ =>
        {
            if (model.IsSettings) model.Section = Sections.All;
            Dispatcher.BeginInvoke(() => { SearchBox.Focus(); SearchBox.SelectAll(); }, System.Windows.Threading.DispatcherPriority.Input);
        }), Key.F, ModifierKeys.Control));
        InputBindings.Add(new KeyBinding(model.AddCommand, Key.N, ModifierKeys.Control));
        InputBindings.Add(new KeyBinding(model.RefreshCommand, Key.F5, ModifierKeys.None));
        InputBindings.Add(new KeyBinding(model.NavigateCommand, Key.OemComma, ModifierKeys.Control) { CommandParameter = MainViewModel.SettingsId });
        Loaded += (_, _) => AnimatePage();
    }

    private void AnimatePage()
    {
        ContentScroll.ScrollToTop();
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        PageHost.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(260)) { EasingFunction = ease });
        ((TranslateTransform)PageHost.RenderTransform).BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(10, 0, TimeSpan.FromMilliseconds(300)) { EasingFunction = ease });
    }

    private void SearchShell_MouseLeftButtonDown(object sender, MouseButtonEventArgs args)
    {
        if (SearchBox.IsKeyboardFocused) return;
        SearchBox.Focus();
        args.Handled = true;
    }

    private void SearchBox_KeyDown(object sender, KeyEventArgs args)
    {
        if (args.Key != Key.Escape || string.IsNullOrEmpty(SearchBox.Text)) return;
        model.Search = "";
        args.Handled = true;
    }

    private void Edit(LibraryEntry? entry)
    {
        var dialog = new EntryDialog(entry, model.ShowGames, model.ShowApps) { Owner = this };
        if (dialog.ShowDialog() != true) return;
        if (dialog.RemoveRequested)
        {
            model.RemoveCommand.Execute(entry);
            return;
        }
        var edited = entry ?? new LibraryEntry
        {
            Id = "manual:" + Guid.NewGuid().ToString("N"),
            Source = LibraryEntry.ManualSource,
            IsManual = true,
            Target = dialog.TargetPath,
            LaunchType = dialog.TargetPath.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase) ? "shortcut" : "file"
        };
        if (edited.IsManual) edited.Kind = dialog.EntryKind;
        if (edited.IsManual && edited.LaunchType == "file")
        {
            edited.Arguments = dialog.LaunchArguments;
            edited.WorkingDirectory = dialog.WorkingFolder;
        }
        try
        {
            var image = dialog.ClearImage ? null : dialog.NewImagePath is null ? entry?.CustomImagePath : model.CopyImage(dialog.NewImagePath);
            model.SaveEntry(edited, dialog.EntryName, image);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            model.ShowFailure(Loc.Get("Error.Record"), ex);
        }
    }
}
