using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace Launchr.Core;

public sealed class LibraryDiscovery
{
    public List<string> Warnings { get; } = [];

    public IReadOnlyList<LibraryEntry> Scan()
    {
        Warnings.Clear();
        var found = new List<LibraryEntry>();
        ScanSteam(found);
        ScanEpic(found);
        ScanAppsFolder(found);
        return Deduplicate(found);
    }

    public static IReadOnlyList<LibraryEntry> Deduplicate(IEnumerable<LibraryEntry> entries)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        return entries.Where(entry => seen.Add(Identity(entry))).ToList();
    }

    public static string Identity(LibraryEntry entry)
    {
        if (entry.LaunchType is "steam" or "app" or "epic") return entry.LaunchType + ":" + entry.Target;
        if (entry.LaunchType == "shortcut")
        {
            var resolved = ResolveShortcut(entry.Target);
            if (resolved is not null && Path.GetFileName(resolved.Value.Target).Equals("steam.exe", StringComparison.OrdinalIgnoreCase))
            {
                var launch = Regex.Match(resolved.Value.Arguments, @"-applaunch\s+(?<id>\d+)", RegexOptions.IgnoreCase);
                if (launch.Success) return "steam:" + launch.Groups["id"].Value;
            }
            if (resolved is not null && Path.IsPathFullyQualified(resolved.Value.Target))
                return "file:" + Path.GetFullPath(resolved.Value.Target) + "|" + resolved.Value.Arguments + "|" + resolved.Value.WorkingDirectory;
            return "shortcut:" + Path.GetFullPath(entry.Target);
        }
        return "file:" + Path.GetFullPath(entry.Target);
    }

    public static (string Target, string Arguments, string WorkingDirectory)? ResolveShortcut(string path)
    {
        if (!File.Exists(path)) return null;
        try
        {
            var type = Type.GetTypeFromProgID("WScript.Shell");
            if (type is null) return null;
            dynamic shell = Activator.CreateInstance(type)!;
            dynamic shortcut = shell.CreateShortcut(path);
            return ((string)shortcut.TargetPath, (string)shortcut.Arguments, (string)shortcut.WorkingDirectory);
        }
        catch { return null; }
    }

    private void ScanAppsFolder(List<LibraryEntry> found)
    {
        try
        {
            var gameExecutables = found.Select(entry => entry.IconPath)
                .Where(path => !string.IsNullOrWhiteSpace(path))
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
            var type = Type.GetTypeFromProgID("Shell.Application");
            if (type is null) return;
            dynamic shell = Activator.CreateInstance(type)!;
            dynamic folder = shell.NameSpace("shell:AppsFolder");
            if (folder is null) return;
            foreach (var item in folder.Items())
            {
                try
                {
                    string? id = item.ExtendedProperty("System.AppUserModel.ID") as string;
                    if (string.IsNullOrWhiteSpace(id)) continue;
                    string? path = item.Path as string;
                    if (id.EndsWith(".chm", StringComparison.OrdinalIgnoreCase)) continue;
                    var steamId = Regex.Match(id, @"^steam://rungameid/(?<id>\d+)$", RegexOptions.IgnoreCase);
                    if (steamId.Success && found.Any(entry => entry.LaunchType == "steam" && entry.Target == steamId.Groups["id"].Value)) continue;
                    if (id.StartsWith(EpicUri, StringComparison.OrdinalIgnoreCase))
                    {
                        var epicApp = Uri.UnescapeDataString(id[EpicUri.Length..].Split('?')[0]).Split(':')[^1];
                        if (found.Any(entry => entry.Id.Equals("epic:" + epicApp, StringComparison.OrdinalIgnoreCase))) continue;
                    }
                    if (path is not null && path.StartsWith("{6D809377-6AF0-444B-8957-A3773F02200E}\\", StringComparison.OrdinalIgnoreCase))
                        path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), path[39..]);
                    if (path is not null && path.StartsWith("{7C5A40EF-A0FB-4BFC-874A-C0F2E0B9FA8E}\\", StringComparison.OrdinalIgnoreCase))
                        path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), path[39..]);
                    if (path is not null && Path.IsPathFullyQualified(path) && gameExecutables.Contains(path)) continue;
                    found.Add(new LibraryEntry { Id = "app:" + id, Name = (string)item.Name, Source = "Windows", LaunchType = "app", Target = id });
                }
                catch (Exception ex) { Warnings.Add($"Application Windows ignorée : {ex.Message}"); }
            }
        }
        catch (Exception ex) { Warnings.Add($"Applications Windows indisponibles : {ex.Message}"); }
    }

    public static IReadOnlyList<string> SteamLibraries(string steamRoot, string? libraryFile = null)
    {
        var paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (Directory.Exists(steamRoot)) paths.Add(steamRoot);
        libraryFile ??= Path.Combine(steamRoot, "steamapps", "libraryfolders.vdf");
        if (!File.Exists(libraryFile)) return paths.ToList();
        var text = File.ReadAllText(libraryFile);
        foreach (Match match in Regex.Matches(text, "\"path\"\\s*\"(?<path>(?:\\\\.|[^\"\\\\])*)\"", RegexOptions.IgnoreCase))
        {
            var path = match.Groups["path"].Value.Replace("\\\\", "\\");
            if (Directory.Exists(path)) paths.Add(path);
        }
        return paths.ToList();
    }

    public static LibraryEntry? ParseManifest(string file)
    {
        var text = File.ReadAllText(file);
        var id = Regex.Match(text, "\"appid\"\\s*\"(?<value>\\d+)\"", RegexOptions.IgnoreCase).Groups["value"].Value;
        var name = Regex.Match(text, "\"name\"\\s*\"(?<value>[^\"]+)\"", RegexOptions.IgnoreCase).Groups["value"].Value;
        var installDir = Regex.Match(text, "\"installdir\"\\s*\"(?<value>[^\"]+)\"", RegexOptions.IgnoreCase).Groups["value"].Value;
        if (id.Length == 0 || name.Length == 0 || installDir.Length == 0 || installDir.Contains("..") || !Directory.Exists(Path.Combine(Path.GetDirectoryName(file)!, "common", installDir))) return null;
        return new LibraryEntry { Id = "steam:" + id, Name = name, Kind = "Jeu", Source = "Steam", LaunchType = "steam", Target = id };
    }

    public const string EpicUri = "com.epicgames.launcher://apps/";

    public static LibraryEntry? ParseEpicManifest(string file)
    {
        using var document = JsonDocument.Parse(File.ReadAllText(file));
        var root = document.RootElement;
        string Text(string property) => root.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() ?? "" : "";
        var appName = Text("AppName");
        var name = Text("DisplayName");
        var location = Text("InstallLocation");
        var catalog = Text("CatalogNamespace");
        var item = Text("CatalogItemId");
        var mainGame = Text("MainGameAppName");
        if (appName.Length == 0 || name.Length == 0 || catalog.Length == 0 || item.Length == 0 || !Directory.Exists(location)) return null;
        if (root.TryGetProperty("bIsIncompleteInstall", out var incomplete) && incomplete.ValueKind == JsonValueKind.True) return null;
        // Les DLC ont leur propre manifeste rattaché au jeu principal.
        if (mainGame.Length > 0 && !mainGame.Equals(appName, StringComparison.OrdinalIgnoreCase)) return null;
        if (root.TryGetProperty("AppCategories", out var categories) && categories.ValueKind == JsonValueKind.Array
            && !categories.EnumerateArray().Any(category => string.Equals(category.GetString(), "games", StringComparison.OrdinalIgnoreCase))) return null;
        var executable = Text("LaunchExecutable");
        var executablePath = executable.Length > 0 && !Path.IsPathRooted(executable) && !executable.Contains("..") ? Path.Combine(location, executable) : null;
        return new LibraryEntry
        {
            Id = "epic:" + appName, Name = name, Kind = "Jeu", Source = "Epic Games", LaunchType = "epic",
            Target = $"{catalog}:{item}:{appName}", IconPath = File.Exists(executablePath) ? Path.GetFullPath(executablePath!) : null
        };
    }

    private void ScanEpic(List<LibraryEntry> found)
    {
        var dataPath = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\WOW6432Node\Epic Games\EpicGamesLauncher")?.GetValue("AppDataPath")?.ToString();
        var folder = string.IsNullOrWhiteSpace(dataPath)
            ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Epic", "EpicGamesLauncher", "Data", "Manifests")
            : Path.Combine(dataPath, "Manifests");
        if (!Directory.Exists(folder)) return;
        try
        {
            foreach (var file in Directory.EnumerateFiles(folder, "*.item"))
            {
                try
                {
                    var entry = ParseEpicManifest(file);
                    if (entry is not null) found.Add(entry);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException) { Warnings.Add($"Manifeste Epic Games ignoré : {file} ({ex.Message})"); }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Warnings.Add($"Epic Games indisponible : {ex.Message}"); }
    }

    public static string? FindSteamCover(string steamRoot, string appId)
    {
        var cache = Path.Combine(steamRoot, "appcache", "librarycache");
        var legacy = Path.Combine(cache, appId + "_library_600x900.jpg");
        var folder = Path.Combine(cache, appId);
        if (!Directory.Exists(folder)) return File.Exists(legacy) ? legacy : null;
        var direct = Path.Combine(folder, "library_600x900.jpg");
        if (File.Exists(direct)) return direct;
        // Les versions récentes de Steam rangent les visuels dans des sous-dossiers nommés par empreinte.
        foreach (var name in new[] { "library_600x900.jpg", "library_capsule.jpg" })
        {
            var nested = Directory.EnumerateFiles(folder, name, SearchOption.AllDirectories).FirstOrDefault();
            if (nested is not null) return nested;
        }
        return File.Exists(legacy) ? legacy : null;
    }

    private void ScanSteam(List<LibraryEntry> found)
    {
        var roots = new[] { Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam")?.GetValue("SteamPath")?.ToString(), Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Steam") };
        foreach (var root in roots.Where(path => !string.IsNullOrWhiteSpace(path)).Select(path => Path.GetFullPath(path!)).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            try
            {
                foreach (var library in SteamLibraries(root))
                {
                    foreach (var file in Directory.EnumerateFiles(Path.Combine(library, "steamapps"), "appmanifest_*.acf"))
                    {
                        try
                        {
                            var entry = ParseManifest(file);
                            if (entry is null) continue;
                            entry.ImagePath = FindSteamCover(root, entry.Target);
                            found.Add(entry);
                        }
                        catch (Exception ex) { Warnings.Add($"Manifeste Steam ignoré : {file} ({ex.Message})"); }
                    }
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Warnings.Add($"Steam indisponible : {ex.Message}"); }
        }
    }
}