using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace Launchr.Core;

public enum SourceState { Found, NotInstalled, Error }

// Detail : texte technique destiné au journal, jamais affiché tel quel.
public sealed record SourceStatus(string Source, SourceState State, int Count, string? Detail);

public sealed record SourceScan(SourceStatus Status, IReadOnlyList<LibraryEntry> Entries);

public sealed record DiscoveryLocations(IReadOnlyList<string> SteamRoots, string EpicManifests, string BattleNetDatabase)
{
    public static DiscoveryLocations Detect()
    {
        var programData = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
        var steamRoots = new[] { Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam")?.GetValue("SteamPath")?.ToString(), Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Steam") }
            .Where(path => !string.IsNullOrWhiteSpace(path)).Select(path => path!).ToList();
        var epicData = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\WOW6432Node\Epic Games\EpicGamesLauncher")?.GetValue("AppDataPath")?.ToString();
        var epicManifests = string.IsNullOrWhiteSpace(epicData)
            ? Path.Combine(programData, "Epic", "EpicGamesLauncher", "Data", "Manifests")
            : Path.Combine(epicData, "Manifests");
        return new DiscoveryLocations(steamRoots, epicManifests, Path.Combine(programData, "Battle.net", "Agent", "product.db"));
    }
}

public sealed class LibraryDiscovery(DiscoveryLocations? locations = null)
{
    public const string Steam = "Steam";
    public const string Epic = "Epic";
    public const string BattleNet = "BattleNet";
    public const string Windows = "Windows";

    // Ordre de détection : les applications Windows sont filtrées d'après les jeux déjà trouvés.
    public static IReadOnlyList<string> Sources { get; } = [Steam, Epic, BattleNet, Windows];

    public static string? SourceOf(LibraryEntry entry) => entry.LaunchType switch
    {
        "steam" => Steam,
        "epic" => Epic,
        "battlenet" => BattleNet,
        "app" => Windows,
        _ => null
    };

    public IReadOnlyList<SourceScan> ScanAll()
    {
        var where = locations ?? DiscoveryLocations.Detect();
        var scans = new List<SourceScan>();
        foreach (var source in Sources) scans.Add(ScanSource(source, scans.SelectMany(scan => scan.Entries).ToList(), where));
        return scans;
    }

    // known : entrées des autres sources, utilisées pour éviter les doublons dans les applications Windows.
    public SourceScan ScanSource(string source, IReadOnlyCollection<LibraryEntry> known) => ScanSource(source, known, locations ?? DiscoveryLocations.Detect());

    private static SourceScan ScanSource(string source, IReadOnlyCollection<LibraryEntry> known, DiscoveryLocations where)
    {
        if (!Sources.Contains(source)) throw new ArgumentOutOfRangeException(nameof(source), source, null);
        var found = new List<LibraryEntry>();
        var errors = new List<string>();
        bool installed;
        try
        {
            installed = source switch
            {
                Steam => ScanSteam(where.SteamRoots, found, errors),
                Epic => ScanEpic(where.EpicManifests, found, errors),
                BattleNet => ScanBattleNet(where.BattleNetDatabase, found, errors),
                _ => ScanAppsFolder(known, found, errors)
            };
        }
        // Une source défaillante ne doit jamais empêcher les autres d'être lues.
        catch (Exception ex)
        {
            installed = true;
            errors.Add(ex.ToString());
        }
        var entries = Deduplicate(found);
        var state = errors.Count > 0 ? SourceState.Error : installed ? SourceState.Found : SourceState.NotInstalled;
        return new SourceScan(new SourceStatus(source, state, entries.Count, errors.Count > 0 ? string.Join(Environment.NewLine, errors) : null), entries);
    }

    // Remplace les entrées de la source actualisée et conserve celles des autres sources.
    public static IReadOnlyList<LibraryEntry> Merge(IEnumerable<LibraryEntry> current, SourceScan refreshed) =>
        Deduplicate(current.Where(entry => SourceOf(entry) != refreshed.Status.Source).Concat(refreshed.Entries)
            .OrderBy(entry => SourceOf(entry) is { } source ? Sources.ToList().IndexOf(source) : Sources.Count));

    public static IReadOnlyList<LibraryEntry> Deduplicate(IEnumerable<LibraryEntry> entries)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        return entries.Where(entry => seen.Add(Identity(entry))).ToList();
    }

    public static string Identity(LibraryEntry entry)
    {
        if (entry.LaunchType is "steam" or "app" or "epic" or "battlenet") return entry.LaunchType + ":" + entry.Target;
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

    private static bool ScanAppsFolder(IReadOnlyCollection<LibraryEntry> known, List<LibraryEntry> found, List<string> errors)
    {
        var gameExecutables = known.Select(entry => entry.IconPath)
            .Where(path => !string.IsNullOrWhiteSpace(path))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        // Les raccourcis Battle.net ont des arguments : Windows leur donne un identifiant généré, seul le nom permet de les rapprocher.
        var battleNetNames = known.Where(entry => entry.LaunchType == "battlenet").Select(entry => entry.Name)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var type = Type.GetTypeFromProgID("Shell.Application") ?? throw new InvalidOperationException("Shell.Application is unavailable.");
        dynamic shell = Activator.CreateInstance(type)!;
        dynamic folder = shell.NameSpace("shell:AppsFolder") ?? throw new InvalidOperationException("shell:AppsFolder is unavailable.");
        foreach (var item in folder.Items())
        {
            try
            {
                string? id = item.ExtendedProperty("System.AppUserModel.ID") as string;
                if (string.IsNullOrWhiteSpace(id)) continue;
                string? path = item.Path as string;
                if (id.EndsWith(".chm", StringComparison.OrdinalIgnoreCase)) continue;
                if (battleNetNames.Contains((string)item.Name)) continue;
                var steamId = Regex.Match(id, @"^steam://rungameid/(?<id>\d+)$", RegexOptions.IgnoreCase);
                if (steamId.Success && known.Any(entry => entry.LaunchType == "steam" && entry.Target == steamId.Groups["id"].Value)) continue;
                if (id.StartsWith(EpicUri, StringComparison.OrdinalIgnoreCase))
                {
                    var epicApp = Uri.UnescapeDataString(id[EpicUri.Length..].Split('?')[0]).Split(':')[^1];
                    if (known.Any(entry => entry.Id.Equals("epic:" + epicApp, StringComparison.OrdinalIgnoreCase))) continue;
                }
                if (path is not null && path.StartsWith("{6D809377-6AF0-444B-8957-A3773F02200E}\\", StringComparison.OrdinalIgnoreCase))
                    path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), path[39..]);
                if (path is not null && path.StartsWith("{7C5A40EF-A0FB-4BFC-874A-C0F2E0B9FA8E}\\", StringComparison.OrdinalIgnoreCase))
                    path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), path[39..]);
                if (path is not null && Path.IsPathFullyQualified(path) && gameExecutables.Contains(path)) continue;
                found.Add(new LibraryEntry { Id = "app:" + id, Name = (string)item.Name, Source = "Windows", LaunchType = "app", Target = id });
            }
            catch (Exception ex) { errors.Add($"Windows app skipped: {ex.Message}"); }
        }
        return true;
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

    private static bool ScanEpic(string folder, List<LibraryEntry> found, List<string> errors)
    {
        if (!Directory.Exists(folder)) return false;
        try
        {
            foreach (var file in Directory.EnumerateFiles(folder, "*.item"))
            {
                try
                {
                    var entry = ParseEpicManifest(file);
                    if (entry is not null) found.Add(entry);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException) { errors.Add($"Epic Games manifest skipped: {file} ({ex.Message})"); }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { errors.Add($"Epic Games unavailable: {ex.Message}"); }
        return true;
    }

    public sealed record BattleNetProduct(string Uid, string ProductCode, string InstallPath, bool Playable);

    // Codes attendus par « Battle.net.exe --exec="launch …" », qui diffèrent souvent du code produit de product.db.
    private static readonly Dictionary<string, string> BattleNetLaunchCodes = new(StringComparer.OrdinalIgnoreCase)
    {
        ["wow"] = "WoW", ["diablo3"] = "D3", ["s1"] = "S1", ["s2"] = "S2", ["hs_beta"] = "WTCG", ["heroes"] = "Hero",
        ["prometheus"] = "Pro", ["fenris"] = "Fen", ["osi"] = "OSI", ["w3"] = "W3", ["rtro"] = "RTRO", ["anbs"] = "ANBS",
        ["gryphon"] = "GRY", ["viper"] = "VIPR", ["odin"] = "ODIN", ["lazarus"] = "LAZR", ["zeus"] = "ZEUS", ["fore"] = "FORE",
        ["auks"] = "AUKS", ["pinta"] = "PNTA", ["wlby"] = "WLBY"
    };

    public static IReadOnlyList<BattleNetProduct> ParseBattleNetDatabase(byte[] data)
    {
        var products = new List<BattleNetProduct>();
        foreach (var install in ProtoFields(data).Where(field => field.Number == 1 && field.Bytes is not null))
        {
            string uid = "", code = "", path = "";
            var playable = false;
            foreach (var field in ProtoFields(install.Bytes!))
            {
                if (field.Bytes is null) continue;
                if (field.Number == 1) uid = Encoding.UTF8.GetString(field.Bytes);
                else if (field.Number == 2) code = Encoding.UTF8.GetString(field.Bytes);
                else if (field.Number == 3) path = ProtoFields(field.Bytes).Where(setting => setting.Number == 1 && setting.Bytes is not null).Select(setting => Encoding.UTF8.GetString(setting.Bytes!)).LastOrDefault() ?? "";
                else if (field.Number == 4)
                    playable = ProtoFields(field.Bytes).Where(state => state.Number == 1 && state.Bytes is not null)
                        .SelectMany(state => ProtoFields(state.Bytes!)).Any(flag => flag.Number == 2 && flag.Bytes is null && flag.Value != 0);
            }
            if (uid.Length > 0) products.Add(new BattleNetProduct(uid, code, path, playable));
        }
        return products;
    }

    public static LibraryEntry? ToBattleNetEntry(BattleNetProduct product, string? displayName, string? displayIcon)
    {
        if (!product.Playable || product.ProductCode is "agent" or "bna" || product.InstallPath.Length == 0 || !Directory.Exists(product.InstallPath)) return null;
        var code = BattleNetLaunchCodes.GetValueOrDefault(product.Uid) ?? product.ProductCode;
        if (!Regex.IsMatch(code, "^[A-Za-z0-9_]+$")) return null;
        var folder = Path.GetFullPath(product.InstallPath).TrimEnd(Path.DirectorySeparatorChar);
        var icon = displayIcon?.Split(',')[0].Trim('"', ' ');
        return new LibraryEntry
        {
            Id = "battlenet:" + product.Uid, Name = string.IsNullOrWhiteSpace(displayName) ? Path.GetFileName(folder) : displayName,
            Kind = "Jeu", Source = "Battle.net", LaunchType = "battlenet", Target = code,
            IconPath = File.Exists(icon) ? Path.GetFullPath(icon) : Directory.EnumerateFiles(folder, "* Launcher.exe").FirstOrDefault()
        };
    }

    private static bool ScanBattleNet(string database, List<LibraryEntry> found, List<string> errors)
    {
        if (!File.Exists(database)) return false;
        try
        {
            var registered = new Dictionary<string, (string? Name, string? Icon)>(StringComparer.OrdinalIgnoreCase);
            using (var uninstall = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry32).OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall"))
            {
                foreach (var name in uninstall?.GetSubKeyNames() ?? [])
                {
                    using var key = uninstall!.OpenSubKey(name);
                    var uid = Regex.Match(key?.GetValue("UninstallString")?.ToString() ?? "", @"Battle\.net.*--uid=(?<uid>[^\s""]+)", RegexOptions.IgnoreCase);
                    if (uid.Success) registered[uid.Groups["uid"].Value] = (key!.GetValue("DisplayName")?.ToString(), key.GetValue("DisplayIcon")?.ToString());
                }
            }
            foreach (var product in ParseBattleNetDatabase(File.ReadAllBytes(database)))
            {
                registered.TryGetValue(product.Uid, out var info);
                var entry = ToBattleNetEntry(product, info.Name, info.Icon);
                if (entry is not null) found.Add(entry);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or System.Security.SecurityException) { errors.Add($"Battle.net unavailable: {ex.Message}"); }
        return true;
    }

    private static List<(int Number, ulong Value, byte[]? Bytes)> ProtoFields(byte[] data)
    {
        var fields = new List<(int, ulong, byte[]?)>();
        var position = 0;
        while (position < data.Length)
        {
            var key = ReadVarint(data, ref position);
            var number = (int)(key >> 3);
            switch (key & 7)
            {
                case 0: fields.Add((number, ReadVarint(data, ref position), null)); break;
                case 1: position += 8; break;
                case 2:
                    var length = ReadVarint(data, ref position);
                    if (length > (ulong)(data.Length - position)) throw new InvalidDataException("product.db tronqué.");
                    fields.Add((number, 0, data[position..(position + (int)length)]));
                    position += (int)length;
                    break;
                case 5: position += 4; break;
                default: throw new InvalidDataException("product.db illisible.");
            }
        }
        if (position > data.Length) throw new InvalidDataException("product.db tronqué.");
        return fields;
    }

    private static ulong ReadVarint(byte[] data, ref int position)
    {
        ulong value = 0;
        for (var shift = 0; shift < 64 && position < data.Length; shift += 7)
        {
            var current = data[position++];
            value |= (ulong)(current & 0x7F) << shift;
            if (current < 0x80) return value;
        }
        throw new InvalidDataException("product.db illisible.");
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

    private static bool ScanSteam(IReadOnlyList<string> roots, List<LibraryEntry> found, List<string> errors)
    {
        var installed = false;
        foreach (var root in roots.Where(path => !string.IsNullOrWhiteSpace(path)).Select(Path.GetFullPath).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            if (!Directory.Exists(root)) continue;
            installed = true;
            try
            {
                foreach (var library in SteamLibraries(root))
                {
                    var apps = Path.Combine(library, "steamapps");
                    if (!Directory.Exists(apps)) continue;
                    foreach (var file in Directory.EnumerateFiles(apps, "appmanifest_*.acf"))
                    {
                        try
                        {
                            var entry = ParseManifest(file);
                            if (entry is null) continue;
                            entry.ImagePath = FindSteamCover(root, entry.Target);
                            found.Add(entry);
                        }
                        catch (Exception ex) { errors.Add($"Steam manifest skipped: {file} ({ex.Message})"); }
                    }
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { errors.Add($"Steam unavailable: {ex.Message}"); }
        }
        return installed;
    }
}