using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Launchr.Core;

namespace Launchr.Views;

public sealed class EntryArtwork : Control
{
    // Teintes sombres et plates : aucune illustration générée ne doit concurrencer l'accent ni ressembler à un dégradé décoratif.
    private static readonly Color[] Palettes =
    [
        Color.FromRgb(0x1F, 0x20, 0x1D),
        Color.FromRgb(0x23, 0x26, 0x1E),
        Color.FromRgb(0x1D, 0x22, 0x21),
        Color.FromRgb(0x26, 0x23, 0x1D),
        Color.FromRgb(0x22, 0x20, 0x25),
        Color.FromRgb(0x1C, 0x21, 0x25)
    ];

    public static readonly DependencyProperty EntryProperty = DependencyProperty.Register(nameof(Entry), typeof(LibraryEntry), typeof(EntryArtwork), new PropertyMetadata(null, (d, e) => ((EntryArtwork)d).OnEntryChanged(e.OldValue as LibraryEntry, e.NewValue as LibraryEntry)));
    public static readonly DependencyProperty CornerRadiusProperty = DependencyProperty.Register(nameof(CornerRadius), typeof(CornerRadius), typeof(EntryArtwork));
    public static readonly DependencyProperty IconScaleProperty = DependencyProperty.Register(nameof(IconScale), typeof(double), typeof(EntryArtwork), new PropertyMetadata(54.0));
    private static readonly DependencyPropertyKey FallbackBrushKey = DependencyProperty.RegisterReadOnly(nameof(FallbackBrush), typeof(Brush), typeof(EntryArtwork), new PropertyMetadata(null));
    private static readonly DependencyPropertyKey CoverBrushKey = DependencyProperty.RegisterReadOnly(nameof(CoverBrush), typeof(Brush), typeof(EntryArtwork), new PropertyMetadata(null));
    private static readonly DependencyPropertyKey IconSourceKey = DependencyProperty.RegisterReadOnly(nameof(IconSource), typeof(ImageSource), typeof(EntryArtwork), new PropertyMetadata(null));
    private static readonly DependencyPropertyKey InitialsKey = DependencyProperty.RegisterReadOnly(nameof(Initials), typeof(string), typeof(EntryArtwork), new PropertyMetadata(""));
    private static readonly DependencyPropertyKey HasCoverKey = DependencyProperty.RegisterReadOnly(nameof(HasCover), typeof(bool), typeof(EntryArtwork), new PropertyMetadata(false));
    private static readonly DependencyPropertyKey HasIconKey = DependencyProperty.RegisterReadOnly(nameof(HasIcon), typeof(bool), typeof(EntryArtwork), new PropertyMetadata(false));
    public static readonly DependencyProperty FallbackBrushProperty = FallbackBrushKey.DependencyProperty;
    public static readonly DependencyProperty CoverBrushProperty = CoverBrushKey.DependencyProperty;
    public static readonly DependencyProperty IconSourceProperty = IconSourceKey.DependencyProperty;
    public static readonly DependencyProperty InitialsProperty = InitialsKey.DependencyProperty;
    public static readonly DependencyProperty HasCoverProperty = HasCoverKey.DependencyProperty;
    public static readonly DependencyProperty HasIconProperty = HasIconKey.DependencyProperty;

    private int version;

    public LibraryEntry? Entry { get => (LibraryEntry?)GetValue(EntryProperty); set => SetValue(EntryProperty, value); }
    public CornerRadius CornerRadius { get => (CornerRadius)GetValue(CornerRadiusProperty); set => SetValue(CornerRadiusProperty, value); }
    public double IconScale { get => (double)GetValue(IconScaleProperty); set => SetValue(IconScaleProperty, value); }
    public Brush? FallbackBrush => (Brush?)GetValue(FallbackBrushKey.DependencyProperty);
    public Brush? CoverBrush => (Brush?)GetValue(CoverBrushKey.DependencyProperty);
    public ImageSource? IconSource => (ImageSource?)GetValue(IconSourceKey.DependencyProperty);
    public string Initials => (string)GetValue(InitialsKey.DependencyProperty);
    public bool HasCover => (bool)GetValue(HasCoverKey.DependencyProperty);
    public bool HasIcon => (bool)GetValue(HasIconKey.DependencyProperty);

    private void OnEntryChanged(LibraryEntry? previous, LibraryEntry? next)
    {
        if (previous is not null) PropertyChangedEventManager.RemoveHandler(previous, OnEntryPropertyChanged, "");
        if (next is not null) PropertyChangedEventManager.AddHandler(next, OnEntryPropertyChanged, "");
        Refresh();
    }

    private void OnEntryPropertyChanged(object? sender, PropertyChangedEventArgs args)
    {
        if (args.PropertyName is nameof(LibraryEntry.ArtworkPath) or nameof(LibraryEntry.DisplayName) or nameof(LibraryEntry.IsGame)) Refresh();
    }

    private async void Refresh()
    {
        var current = ++version;
        var entry = Entry;
        if (entry is null) { Apply(Artwork.None); return; }
        SetValue(FallbackBrushKey, PaletteFor(entry.DisplayName));
        SetValue(InitialsKey, InitialsOf(entry.DisplayName));
        var request = ArtworkLoader.GetAsync(entry);
        if (request.IsCompleted) { Apply(request.Result); return; }
        Apply(Artwork.None);
        var artwork = await request;
        if (current != version) return;
        Apply(artwork);
        if ((artwork.Cover ?? artwork.Icon) is not null && GetTemplateChild("PART_Art") is UIElement art)
            art.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(220)) { EasingFunction = new QuadraticEase() });
    }

    private void Apply(Artwork artwork)
    {
        Brush? cover = null;
        if (artwork.Cover is not null)
        {
            var brush = new ImageBrush(artwork.Cover) { Stretch = Stretch.UniformToFill };
            brush.Freeze();
            cover = brush;
        }
        SetValue(CoverBrushKey, cover);
        SetValue(IconSourceKey, artwork.Icon);
        SetValue(HasCoverKey, cover is not null);
        SetValue(HasIconKey, cover is null && artwork.Icon is not null);
    }

    public static string InitialsOf(string name)
    {
        var words = name.Split([' ', '-', '_', '.', ':'], StringSplitOptions.RemoveEmptyEntries).Where(word => char.IsLetterOrDigit(word[0])).ToArray();
        if (words.Length == 0) return "?";
        return words.Length == 1 ? char.ToUpperInvariant(words[0][0]).ToString() : string.Concat(char.ToUpperInvariant(words[0][0]), char.ToUpperInvariant(words[1][0]));
    }

    private static Brush PaletteFor(string name)
    {
        // Empreinte FNV-1a : stable d'une exécution à l'autre, contrairement à string.GetHashCode.
        var hash = 2166136261u;
        foreach (var character in name) hash = (hash ^ character) * 16777619u;
        var brush = new SolidColorBrush(Palettes[hash % (uint)Palettes.Length]);
        brush.Freeze();
        return brush;
    }
}
