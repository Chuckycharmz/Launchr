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
}