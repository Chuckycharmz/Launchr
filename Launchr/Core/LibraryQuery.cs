namespace Launchr.Core;

public static class Sections
{
    public const string Favorites = "favorites";
    public const string Recent = "recent";
    public const string All = "all";
    public const string Games = "games";
    public const string Apps = "apps";
}

public static class LibraryQuery
{
    public static IEnumerable<LibraryEntry> Filter(IEnumerable<LibraryEntry> entries, string search, string? source, string section, bool recentFirst)
    {
        if (!string.IsNullOrWhiteSpace(search)) entries = entries.Where(e => e.DisplayName.Contains(search, StringComparison.CurrentCultureIgnoreCase));
        if (!string.IsNullOrEmpty(source)) entries = entries.Where(e => e.Source == source);
        entries = section switch
        {
            Sections.Games => entries.Where(e => e.IsGame),
            Sections.Apps => entries.Where(e => !e.IsGame),
            Sections.Favorites => entries.Where(e => e.IsFavorite),
            Sections.Recent => entries.Where(e => e.LastLaunched.HasValue),
            _ => entries
        };
        return recentFirst || section == Sections.Recent ? entries.OrderByDescending(e => e.LastLaunched).ThenBy(e => e.DisplayName) : entries.OrderBy(e => e.DisplayName);
    }

    // Nom de ce que la recherche peut trouver : l'onglet Jeux ou Applications prime, sinon les catégories affichées.
    public static string SearchNoun(string section, bool showGames, bool showApps) => section switch
    {
        Sections.Games => "Game",
        Sections.Apps => "App",
        _ => (showGames, showApps) switch { (true, false) => "Game", (false, true) => "App", _ => "Both" }
    };

    // Nombre d'éléments que la recherche peut atteindre dans la vue courante (onglet + source), avant toute saisie.
    public static int Searchable(IEnumerable<LibraryEntry> entries, string? source, string section) => Filter(entries, "", source, section, false).Count();
}