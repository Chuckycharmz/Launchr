using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using System.Runtime.CompilerServices;
using Launchr.Core;

namespace Launchr.ViewModels;

public sealed class MainViewModel : INotifyPropertyChanged
{
    public const string SettingsId = "settings";
    private const string AllSources = "";

    private readonly LibraryStore store = new();
    private readonly LibraryDiscovery discovery = new();
    private readonly Dictionary<string, Choice> sourceChoices = [];
    private LibraryData data = new();
    private List<LibraryEntry> detected = [];
    private readonly Dictionary<string, SourceStatus> sourceStates = [];
    private List<LibraryEntry> entries = [];
    private SectionItem current;
    private string search = "";
    private string source = AllSources;
    private Choice sort;
    private string status = "";
    private string? errorTitle;
    private string? errorMessage;
    private bool isBusy;
    private bool hasLoaded;
    private bool isGrid = true;
    private bool isCompact;
    private int searchVersion;
    private int searchableCount;

    public event PropertyChangedEventHandler? PropertyChanged;
    public event Action<LibraryEntry?>? EditRequested;
    public event Action? SectionChanged;

    public ObservableCollection<LibraryEntry> Visible { get; } = [];
    public ObservableCollection<LibraryEntry> Favorites { get; } = [];
    public ObservableCollection<LibraryEntry> Recent { get; } = [];
    public ObservableCollection<LibraryEntry> FavoriteGames { get; } = [];
    public ObservableCollection<LibraryEntry> FavoriteApps { get; } = [];
    public ObservableCollection<Choice> Sources { get; } = [];
    public ObservableCollection<SourceStatusItem> SourceStatuses { get; } = [];
    public bool HasSourceStatuses => SourceStatuses.Count > 0;
    public Choice[] SortOptions { get; } = [new("name"), new("recent")];
    public int[] Skeletons { get; } = Enumerable.Range(0, 8).ToArray();
    public SectionItem[] QuickSections { get; }
    public SectionItem[] LibrarySections { get; }
    public SectionItem SettingsSection { get; }

    public SectionItem CurrentSection => current;
    public bool IsSettings => current == SettingsSection;
    public bool ShowGames { get => data.ShowGames; set => SetCategories(value, data.ShowApps); }
    public bool ShowApps { get => data.ShowApps; set => SetCategories(data.ShowGames, value); }
    public bool CanToggleGames => data.ShowApps;
    public bool CanToggleApps => data.ShowGames;
    public string AddLabel => Loc.Get(ByCategory("Add.Game", "Add.App", "Add.Both"));
    public string AddTooltip => AddLabel + " (Ctrl+N)";
    public string SearchPlaceholder => SearchPlaceholderFor("Search." + LibraryQuery.SearchNoun(Section, data.ShowGames, data.ShowApps), searchableCount);
    public string DataFolder => store.DirectoryPath;
    public string VersionLabel => Loc.Format("Settings.Version", Assembly.GetEntryAssembly()?.GetName().Version?.ToString(3) ?? "1.0.0");
    public string Section { get => current.Id; set => Navigate(value); }
    public string Search { get => search; set { if (search == value) return; search = value; Changed(); Changed(nameof(HasSearch)); _ = RefreshAfterTypingAsync(); } }
    public Choice SelectedSource { get => SourceChoice(source); set { if (value is null || source == value.Id) return; source = value.Id; Changed(); RefreshView(); } }
    public Choice SelectedSort { get => sort; set { if (value is null || sort == value) return; sort = value; Changed(); RefreshView(); } }
    public bool IsFrench { get => Loc.IsFrench; set => SetLanguage(value); }
    public string Status { get => status; private set { status = value; Changed(); } }
    public string? ErrorTitle { get => errorTitle; private set { errorTitle = value; Changed(); } }
    public string? ErrorMessage { get => errorMessage; private set { errorMessage = value; Changed(); Changed(nameof(HasError)); } }
    public bool HasError => !string.IsNullOrWhiteSpace(ErrorMessage);
    public bool HasSearch => !string.IsNullOrEmpty(Search);
    public bool IsBusy { get => isBusy; private set { isBusy = value; Changed(); Changed(nameof(IsInitialLoading)); Changed(nameof(IsEmpty)); RefreshCommand.Notify(); RefreshSourceCommand.Notify(); } }
    public bool IsInitialLoading => IsBusy && !hasLoaded;
    public bool IsGrid { get => isGrid; set { if (isGrid == value) return; isGrid = value; Changed(); data.View = value ? "Grille" : "Liste"; Persist(); } }
    public bool IsCompact { get => isCompact; set { if (isCompact == value) return; isCompact = value; Changed(); } }
    public bool ShowHighlights => Section == Sections.All && string.IsNullOrWhiteSpace(Search) && source == AllSources;
    public bool HasFavorites => ShowHighlights && Favorites.Count > 0;
    public bool HasRecent => ShowHighlights && Recent.Count > 0;
    public bool IsFavoritesSplit => Section == Sections.Favorites && data.ShowGames && data.ShowApps && Visible.Count > 0;
    public bool HasFavoriteGames => IsFavoritesSplit && FavoriteGames.Count > 0;
    public bool HasFavoriteApps => IsFavoritesSplit && FavoriteApps.Count > 0;
    public bool IsEmpty => !IsInitialLoading && Visible.Count == 0;
    public string CountLabel => Loc.Count(Visible.Count);
    public string Subtitle => current.Subtitle;

    public string EmptyIcon { get; private set; } = "Sparkles";
    public string EmptyTitle { get; private set; } = "";
    public string EmptyHint { get; private set; } = "";
    public string? EmptyActionLabel { get; private set; }
    public string? EmptyActionIcon { get; private set; }
    public RelayCommand? EmptyAction { get; private set; }
    public bool HasEmptyAction => EmptyAction is not null;

    public RelayCommand NavigateCommand { get; }
    public RelayCommand RefreshCommand { get; }
    public RelayCommand RefreshSourceCommand { get; }
    public RelayCommand PlayCommand { get; }
    public RelayCommand FavoriteCommand { get; }
    public RelayCommand AddCommand { get; }
    public RelayCommand EditCommand { get; }
    public RelayCommand RemoveCommand { get; }
    public RelayCommand ClearSearchCommand { get; }
    public RelayCommand ClearFiltersCommand { get; }
    public RelayCommand DismissErrorCommand { get; }
    public RelayCommand OpenDataFolderCommand { get; }

    private IEnumerable<LibraryEntry> Enabled => entries.Where(e => e.IsGame ? data.ShowGames : data.ShowApps);
    private IEnumerable<SectionItem> AllSections => QuickSections.Concat(LibrarySections).Append(SettingsSection);

    public MainViewModel()
    {
        QuickSections = [new(Sections.Favorites, "Star"), new(Sections.Recent, "Clock")];
        LibrarySections = [new(Sections.All, "LayoutGrid"), new(Sections.Games, "Gamepad2"), new(Sections.Apps, "AppWindow")];
        SettingsSection = new(SettingsId, "Settings", hasCount: false);
        sort = SortOptions[0];
        current = QuickSections[0];
        current.IsSelected = true;

        NavigateCommand = new(parameter => { if (parameter is SectionItem item) Navigate(item.Id); else if (parameter is string id) Navigate(id); });
        RefreshCommand = new(_ => _ = ScanAsync(), _ => !IsBusy);
        RefreshSourceCommand = new(parameter => { if (parameter is string id) _ = RefreshSourceAsync(id); }, _ => !IsBusy);
        PlayCommand = new(Play);
        FavoriteCommand = new(ToggleFavorite);
        AddCommand = new(_ => EditRequested?.Invoke(null));
        EditCommand = new(parameter => { if (parameter is LibraryEntry entry) EditRequested?.Invoke(entry); });
        RemoveCommand = new(Remove);
        ClearSearchCommand = new(_ => Search = "");
        ClearFiltersCommand = new(_ => { search = ""; Changed(nameof(Search)); Changed(nameof(HasSearch)); source = AllSources; Changed(nameof(SelectedSource)); RefreshView(); });
        DismissErrorCommand = new(_ => ClearError());
        OpenDataFolderCommand = new(_ => OpenDataFolder());

        // Langue de Windows d'abord, pour qu'une erreur de lecture des réglages soit déjà dans la bonne langue.
        Loc.Apply(LanguageChoice.Resolve(null, CultureInfo.CurrentUICulture));
        Exception? loadError = null;
        try
        {
            data = store.Load();
            isGrid = data.View != "Liste";
            if (!data.ShowGames && !data.ShowApps) data.ShowGames = data.ShowApps = true;
            foreach (var entry in data.Manual) entry.Source = LibraryEntry.ManualSource;
        }
        catch (Exception ex) { loadError = ex; }
        Loc.Apply(LanguageChoice.Resolve(data.Language, CultureInfo.CurrentUICulture));
        Localize();
        status = Loc.Get("Status.Preparing");
        if (loadError is not null) ShowFailure(Loc.Get("Error.Preferences"), loadError);
        ApplyCategories();
        UpdateSources();
        RefreshView();
        _ = ScanAsync();
    }

    public async Task ScanAsync()
    {
        if (IsBusy) return;
        IsBusy = true;
        Status = Loc.Get("Status.Scanning");
        try
        {
            var scans = await Task.Run(discovery.ScanAll);
            detected = LibraryDiscovery.Deduplicate(scans.SelectMany(scan => scan.Entries)).ToList();
            foreach (var scan in scans) RecordStatus(scan.Status);
            UpdateSourceStatuses();
            RebuildEntries();
            UpdateSources();
            hasLoaded = true;
            RefreshView();
            Status = Loc.Format("Status.Updated", Loc.Count(Enabled.Count()), DateTime.Now);
        }
        catch (Exception ex)
        {
            hasLoaded = true;
            ShowFailure(Loc.Get("Error.Refresh"), ex);
            Status = Loc.Get("Status.ScanFailed");
        }
        finally { IsBusy = false; RefreshView(); }
    }

    public async Task RefreshSourceAsync(string source)
    {
        if (IsBusy || !LibraryDiscovery.Sources.Contains(source)) return;
        IsBusy = true;
        var name = Loc.Get("SourceName." + source);
        Status = Loc.Format("Status.ScanningSource", name);
        try
        {
            var others = detected.Where(entry => LibraryDiscovery.SourceOf(entry) != source).ToList();
            var scan = await Task.Run(() => discovery.ScanSource(source, others));
            detected = LibraryDiscovery.Merge(detected, scan).ToList();
            RecordStatus(scan.Status);
            UpdateSourceStatuses();
            RebuildEntries();
            UpdateSources();
            RefreshView();
            Status = Loc.Format("Status.SourceUpdated", name, Loc.Count(scan.Status.Count));
        }
        catch (Exception ex)
        {
            ShowFailure(Loc.Get("Error.Refresh"), ex);
            Status = Loc.Get("Status.ScanFailed");
        }
        finally { IsBusy = false; RefreshView(); }
    }

    private void RecordStatus(SourceStatus status)
    {
        sourceStates[status.Source] = status;
        if (status.Detail is not null) ErrorLog.Write("Source " + status.Source, status.Detail, store.DirectoryPath);
    }

    private void UpdateSourceStatuses()
    {
        SourceStatuses.Clear();
        foreach (var id in LibraryDiscovery.Sources)
            if (sourceStates.TryGetValue(id, out var state)) SourceStatuses.Add(new SourceStatusItem(state, ErrorLog.FilePath(store.DirectoryPath)));
        Changed(nameof(HasSourceStatuses));
    }

    private void RebuildEntries()
    {
        entries = detected.Concat(data.Manual).ToList();
        foreach (var entry in entries)
            if (data.Preferences.TryGetValue(entry.Id, out var preference)) preference.ApplyTo(entry);
    }

    public void SaveEntry(LibraryEntry entry, string name, string? image)
    {
        if (entry.IsManual)
        {
            entry.Name = name;
            if (!data.Manual.Any(e => e.Id == entry.Id)) data.Manual.Add(entry);
            if (!entries.Any(e => e.Id == entry.Id)) entries.Add(entry);
        }
        else entry.CustomName = name == entry.Name ? null : name;
        entry.CustomImagePath = image;
        SavePreference(entry);
        UpdateSources();
        RefreshView();
        Status = Loc.Format("Status.Saved", entry.DisplayName);
    }

    public string? CopyImage(string? file) => string.IsNullOrWhiteSpace(file) ? null : store.CopyImage(file);

    public void ShowError(string title, string message)
    {
        ErrorTitle = title;
        ErrorMessage = message;
    }

    // Le détail technique va dans le journal ; seul un message localisé est affiché.
    public void ShowFailure(string title, Exception error)
    {
        ErrorLog.Write(title, error, store.DirectoryPath);
        ShowError(title, CoreText.IsUserFacing(error) ? error.Message : Loc.Format("Error.SeeLog", ErrorLog.FilePath(store.DirectoryPath)));
    }

    private void ClearError()
    {
        ErrorTitle = null;
        ErrorMessage = null;
    }

    private void Navigate(string key)
    {
        var target = AllSections.FirstOrDefault(item => item.Id == key);
        if (target is null || target == current || !target.IsVisible) return;
        current.IsSelected = false;
        current = target;
        current.IsSelected = true;
        Changed(nameof(Section));
        Changed(nameof(CurrentSection));
        Changed(nameof(Subtitle));
        Changed(nameof(IsSettings));
        RefreshView();
        SectionChanged?.Invoke();
    }

    private void SetCategories(bool games, bool apps)
    {
        if (games == data.ShowGames && apps == data.ShowApps) return;
        if (!games && !apps)
        {
            Changed(nameof(ShowGames));
            Changed(nameof(ShowApps));
            return;
        }
        var hidden = data.ShowGames && !games ? Loc.Get("Category.Games") : data.ShowApps && !apps ? Loc.Get("Category.Apps") : null;
        data.ShowGames = games;
        data.ShowApps = apps;
        Persist();
        ApplyCategories();
        UpdateSources();
        RefreshView();
        Status = hidden is null ? Loc.Get("Status.CategoryShown") : Loc.Format("Status.CategoryHidden", hidden);
    }

    // « Rechercher parmi N jeux… » dès qu'il y a de quoi compter dans la vue courante ; sinon le libellé sans nombre.
    private static string SearchPlaceholderFor(string key, int count) => count > 1 ? Loc.Format(key + "Count", count) : Loc.Get(key);

    private string ByCategory(string games, string apps, string both) => (data.ShowGames, data.ShowApps) switch { (true, false) => games, (false, true) => apps, _ => both };

    private void Localize()
    {
        foreach (var item in AllSections)
        {
            item.Title = Loc.Get($"Section.{item.Id}");
            item.Subtitle = Loc.Get($"Section.{item.Id}.Hint");
        }
        SortOptions[0].Label = Loc.Get("Sort.Name");
        SortOptions[1].Label = Loc.Get("Sort.Recent");
        foreach (var choice in sourceChoices.Values) choice.Label = SourceLabel(choice.Id);
    }

    private void SetLanguage(bool french)
    {
        if (french == Loc.IsFrench) return;
        Loc.Apply(french ? LanguageChoice.French : LanguageChoice.English);
        data.Language = Loc.Current;
        Persist();
        Localize();
        ApplyCategories();
        UpdateSources();
        UpdateSourceStatuses();
        // Recrée les cartes pour que les convertisseurs (dates, sources) reprennent la nouvelle langue.
        foreach (var list in new[] { Visible, Favorites, Recent, FavoriteGames, FavoriteApps }) list.Clear();
        RefreshView();
        Status = Loc.Get("Status.Language");
        Changed(string.Empty);
    }

    private void ApplyCategories()
    {
        LibrarySections[1].IsVisible = data.ShowGames;
        LibrarySections[2].IsVisible = data.ShowApps;
        QuickSections[0].Subtitle = Loc.Get(ByCategory("Section.favorites.HintGames", "Section.favorites.HintApps", "Section.favorites.Hint"));
        if (!current.IsVisible) Navigate(Sections.All);
        foreach (var property in new[] { nameof(ShowGames), nameof(ShowApps), nameof(CanToggleGames), nameof(CanToggleApps), nameof(AddLabel), nameof(AddTooltip), nameof(SearchPlaceholder), nameof(Subtitle) }) Changed(property);
    }

    private static string SourceLabel(string id) => id == AllSources ? Loc.Get("Filter.AllSources") : Loc.Source(id);

    private Choice SourceChoice(string id)
    {
        if (!sourceChoices.TryGetValue(id, out var choice)) sourceChoices[id] = choice = new Choice(id) { Label = SourceLabel(id) };
        return choice;
    }

    private void UpdateSources()
    {
        var ids = Enabled.Select(e => e.Source).Distinct().OrderBy(SourceLabel, StringComparer.CurrentCulture).Prepend(AllSources).ToList();
        var next = ids.Select(SourceChoice).ToList();
        foreach (var stale in Sources.Except(next).ToList()) Sources.Remove(stale);
        for (var index = 0; index < next.Count; index++)
        {
            var at = Sources.IndexOf(next[index]);
            if (at < 0) Sources.Insert(index, next[index]);
            else if (at != index) Sources.Move(at, index);
        }
        if (!ids.Contains(source)) source = AllSources;
        Changed(nameof(SelectedSource));
    }

    private void OpenDataFolder()
    {
        try
        {
            Directory.CreateDirectory(store.DirectoryPath);
            var explorer = new ProcessStartInfo("explorer.exe");
            explorer.ArgumentList.Add(store.DirectoryPath);
            Process.Start(explorer);
        }
        catch (Exception ex) { ShowFailure(Loc.Get("Error.Folder"), ex); }
    }

    private async Task RefreshAfterTypingAsync()
    {
        var version = ++searchVersion;
        await Task.Delay(120);
        if (version == searchVersion) RefreshView();
    }

    private void Play(object? parameter)
    {
        if (parameter is not LibraryEntry entry) return;
        if (EntryLauncher.Problem(entry) is { } problem)
        {
            ShowError(Loc.Format("Error.Launch", entry.DisplayName), problem);
            return;
        }
        try
        {
            EntryLauncher.Launch(entry);
            entry.LastLaunched = DateTime.Now;
            SavePreference(entry);
            RefreshView();
            ClearError();
            Status = Loc.Format("Status.Launching", entry.DisplayName);
        }
        catch (Exception ex) { ShowFailure(Loc.Format("Error.Launch", entry.DisplayName), ex); }
    }

    private void ToggleFavorite(object? parameter)
    {
        if (parameter is not LibraryEntry entry) return;
        entry.IsFavorite = !entry.IsFavorite;
        SavePreference(entry);
        RefreshView();
        Status = Loc.Format(entry.IsFavorite ? "Status.FavoriteAdded" : "Status.FavoriteRemoved", entry.DisplayName);
    }

    private void Remove(object? parameter)
    {
        if (parameter is not LibraryEntry entry || !entry.IsManual) return;
        data.Manual.RemoveAll(e => e.Id == entry.Id);
        data.Preferences.Remove(entry.Id);
        entries.Remove(entry);
        Persist();
        RefreshView();
        Status = Loc.Format("Status.Removed", entry.DisplayName);
    }

    private void SavePreference(LibraryEntry entry)
    {
        data.Preferences[entry.Id] = EntryPreferences.From(entry);
        Persist();
    }

    private void Persist()
    {
        try { store.Save(data); }
        catch (Exception ex) { ShowFailure(Loc.Get("Error.Save"), ex); }
    }

    private void RefreshView()
    {
        var enabled = Enabled.ToList();
        Replace(Visible, LibraryQuery.Filter(enabled, Search, source, Section, sort == SortOptions[1]));
        searchableCount = LibraryQuery.Searchable(enabled, source, Section);
        var favoritesPage = Section == Sections.Favorites;
        Replace(FavoriteGames, favoritesPage ? Visible.Where(e => e.IsGame) : []);
        Replace(FavoriteApps, favoritesPage ? Visible.Where(e => !e.IsGame) : []);
        Replace(Favorites, enabled.Where(e => e.IsFavorite).OrderBy(e => e.DisplayName, StringComparer.CurrentCulture).Take(6));
        Replace(Recent, enabled.Where(e => e.LastLaunched.HasValue).OrderByDescending(e => e.LastLaunched).Take(6));
        QuickSections[0].Count = enabled.Count(e => e.IsFavorite);
        QuickSections[1].Count = enabled.Count(e => e.LastLaunched.HasValue);
        LibrarySections[0].Count = enabled.Count;
        LibrarySections[1].Count = enabled.Count(e => e.IsGame);
        LibrarySections[2].Count = enabled.Count(e => !e.IsGame);
        UpdateEmptyState(enabled.Count);
        foreach (var property in new[] { nameof(ShowHighlights), nameof(HasFavorites), nameof(HasRecent), nameof(IsFavoritesSplit), nameof(HasFavoriteGames), nameof(HasFavoriteApps), nameof(IsEmpty), nameof(CountLabel), nameof(IsInitialLoading), nameof(SearchPlaceholder) }) Changed(property);
    }

    private void UpdateEmptyState(int available)
    {
        var browse = new RelayCommand(_ => Navigate(Sections.All));
        (EmptyIcon, EmptyTitle, EmptyHint, EmptyActionLabel, EmptyActionIcon, EmptyAction) = (HasSearch || source != AllSources) switch
        {
            true => ("SearchX", HasSearch ? Loc.Format("Empty.NoResults", Search.Trim()) : Loc.Get("Empty.NoSourceItems"),
                Loc.Get("Empty.FiltersHint"), Loc.Get("Empty.ClearFilters"), "X", ClearFiltersCommand),
            false when Section == Sections.Favorites && available > 0 => ("Star", Loc.Get("Empty.NoFavorites"),
                Loc.Get("Empty.FavoritesHint"), Loc.Get("Empty.Browse"), "LayoutGrid", browse),
            false when Section == Sections.Recent && available > 0 => ("Clock", Loc.Get("Empty.NoRecent"),
                Loc.Get("Empty.RecentHint"), Loc.Get("Empty.Browse"), "LayoutGrid", browse),
            false when available > 0 => ("Sparkles", Loc.Get("Empty.NoCategory"),
                Loc.Get("Empty.CategoryHint"), AddLabel, "Plus", AddCommand),
            _ => ("Sparkles", Loc.Get("Empty.Library"),
                Loc.Get("Empty.LibraryHint"), AddLabel, "Plus", AddCommand)
        };
        foreach (var property in new[] { nameof(EmptyIcon), nameof(EmptyTitle), nameof(EmptyHint), nameof(EmptyActionLabel), nameof(EmptyActionIcon), nameof(EmptyAction), nameof(HasEmptyAction) }) Changed(property);
    }

    private static void Replace(ObservableCollection<LibraryEntry> collection, IEnumerable<LibraryEntry> items)
    {
        var next = items.ToList();
        if (collection.SequenceEqual(next)) return;
        collection.Clear();
        foreach (var item in next) collection.Add(item);
    }

    private void Changed([CallerMemberName] string? property = null) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(property));
}
