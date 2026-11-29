using Launchr.Core;

var root = Path.Combine(Path.GetTempPath(), "LaunchrTests-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(root);
var passed = 0;
void Check(bool condition, string name)
{
    if (!condition) throw new Exception("Échec : " + name);
    Console.WriteLine("OK  " + name);
    passed++;
}

try
{
    Check(LibraryDiscovery.Deduplicate([]).Count == 0, "bibliothèque vide");
    var one = new LibraryEntry { Name = "A", Target = Path.Combine(root, "one.exe") };
    var alias = new LibraryEntry { Name = "Alias", Target = one.Target };
    var distinct = new LibraryEntry { Name = "A", Target = Path.Combine(root, "two.exe") };
    Check(LibraryDiscovery.Deduplicate([one, alias, distinct]).Count == 2, "doublon par cible, noms identiques préservés");
    var broken = new LibraryEntry { Name = "Introuvable", LaunchType = "shortcut", Target = Path.Combine(root, "absent.lnk") };
    Check(LibraryDiscovery.Deduplicate([broken]).Count == 1, "raccourci cassé conservé");
    try { EntryLauncher.Launch(broken); throw new Exception("Lancement impossible attendu"); }
    catch (FileNotFoundException) { Check(true, "erreur de lancement compréhensible"); }

    var secondDisk = Path.Combine(root, "autre-disque");
    var steam = Path.Combine(root, "Steam");
    Directory.CreateDirectory(Path.Combine(steam, "steamapps"));
    Directory.CreateDirectory(Path.Combine(secondDisk, "steamapps", "common", "Example Game"));
    File.WriteAllText(Path.Combine(steam, "steamapps", "libraryfolders.vdf"), "\"libraryfolders\" { \"1\" { \"path\" \"" + secondDisk.Replace("\\", "\\\\") + "\" } }");
    var manifest = Path.Combine(secondDisk, "steamapps", "appmanifest_42.acf");
    File.WriteAllText(manifest, "\"AppState\" { \"appid\" \"42\" \"name\" \"Example Game\" \"installdir\" \"Example Game\" }");
    Check(LibraryDiscovery.SteamLibraries(steam).Contains(secondDisk), "bibliothèque Steam secondaire");
    Check(LibraryDiscovery.ParseManifest(manifest)?.Target == "42", "jeu Steam effectivement installé");
    Directory.Delete(Path.Combine(secondDisk, "steamapps", "common", "Example Game"));
    Check(LibraryDiscovery.ParseManifest(manifest) is null, "manifeste orphelin exclu");

    var epicGame = Path.Combine(root, "Epic", "Example");
    Directory.CreateDirectory(epicGame);
    File.WriteAllText(Path.Combine(epicGame, "Game.exe"), "");
    string EpicManifest(string app, string main, string extra = "")
    {
        var file = Path.Combine(root, app + ".item");
        File.WriteAllText(file, $$"""{ "AppName": "{{app}}", "MainGameAppName": "{{main}}", "DisplayName": "Example", "InstallLocation": "{{epicGame.Replace("\\", "\\\\")}}", "LaunchExecutable": "Game.exe", "CatalogNamespace": "ns", "CatalogItemId": "item", "AppCategories": ["public", "games"]{{extra}} }""");
        return file;
    }
    var epic = LibraryDiscovery.ParseEpicManifest(EpicManifest("Example", "Example"));
    Check(epic?.Target == "ns:item:Example" && epic.IsGame && epic.IconPath == Path.Combine(epicGame, "Game.exe"), "jeu Epic Games installé");
    Check(LibraryDiscovery.ParseEpicManifest(EpicManifest("ExampleDlc", "Example")) is null, "DLC Epic Games exclu");
    Check(LibraryDiscovery.ParseEpicManifest(EpicManifest("Partial", "Partial", ", \"bIsIncompleteInstall\": true")) is null, "installation Epic Games incomplète exclue");

    var blizzardGame = Path.Combine(root, "Overwatch");
    Directory.CreateDirectory(blizzardGame);
    byte[] Varint(int value) => value < 0x80 ? [(byte)value] : [(byte)(value & 0x7F | 0x80), .. Varint(value >> 7)];
    byte[] Proto(int field, params byte[][] parts) => [(byte)(field << 3 | 2), .. Varint(parts.Sum(part => part.Length)), .. parts.SelectMany(part => part)];
    byte[] Text(int field, string value) => Proto(field, System.Text.Encoding.UTF8.GetBytes(value));
    byte[] Install(string uid, string code, string path, bool playable) => Proto(1, Text(1, uid), Text(2, code), Proto(3, Text(1, path.Replace('\\', '/'))), Proto(4, Proto(1, [0x08, 0x01, 0x10, (byte)(playable ? 1 : 0)])));
    var products = LibraryDiscovery.ParseBattleNetDatabase([.. Install("prometheus", "pro", blizzardGame, true), .. Install("fenris", "fenris", blizzardGame, false), .. Install("battle.net", "bna", blizzardGame, true)]);
    Check(products.Count == 3 && products[0].Uid == "prometheus" && products[0].Playable && !products[1].Playable, "base Battle.net lue");
    var overwatch = LibraryDiscovery.ToBattleNetEntry(products[0], "Overwatch", null);
    Check(overwatch?.Target == "Pro" && overwatch.Name == "Overwatch" && overwatch.IsGame, "jeu Battle.net installé");
    Check(LibraryDiscovery.ToBattleNetEntry(products[1], null, null) is null, "jeu Battle.net incomplet exclu");
    Check(LibraryDiscovery.ToBattleNetEntry(products[2], null, null) is null, "client Battle.net exclu");
    try { LibraryDiscovery.ParseBattleNetDatabase([0x0a, 0x10, 0x01]); throw new Exception("Erreur de lecture attendue"); }
    catch (InvalidDataException) { Check(true, "base Battle.net tronquée refusée"); }

    one.IsFavorite = true;
    one.LastLaunched = DateTime.Today;
    Check(LibraryQuery.Filter([one, distinct], "a", null, Sections.Favorites, false).SequenceEqual([one]), "recherche et favoris");
    Check(LibraryQuery.Filter([one, distinct], "", null, Sections.Recent, true).SequenceEqual([one]), "récents");
    var steamGame = new LibraryEntry { Name = "Jeu", Source = "Steam", Kind = "Jeu", IsFavorite = true };
    var steamOther = new LibraryEntry { Name = "Autre jeu", Source = "Steam", Kind = "Jeu" };
    var windowsApp = new LibraryEntry { Name = "Outil", Source = "Windows", Kind = "Application", IsFavorite = true };
    LibraryEntry[] searchable = [steamGame, steamOther, windowsApp];
    Check(LibraryQuery.SearchNoun(Sections.Games, true, true) == "Game" && LibraryQuery.SearchNoun(Sections.Apps, true, true) == "App"
        && LibraryQuery.SearchNoun(Sections.Favorites, true, true) == "Both" && LibraryQuery.SearchNoun(Sections.All, false, true) == "App"
        && LibraryQuery.SearchNoun(Sections.Recent, true, false) == "Game"
        && LibraryQuery.Searchable(searchable, null, Sections.All) == 3 && LibraryQuery.Searchable(searchable, null, Sections.Games) == 2
        && LibraryQuery.Searchable(searchable, null, Sections.Favorites) == 2 && LibraryQuery.Searchable(searchable, "Steam", Sections.Favorites) == 1
        && LibraryQuery.Searchable(searchable, "Windows", Sections.Games) == 0, "SearchPlaceholderMatchesTabAndSource");
    var store = new LibraryStore(Path.Combine(root, "profile"));
    store.Save(new LibraryData { Manual = [one], View = "Liste", Preferences = new Dictionary<string, EntryPreferences> { ["manual:1"] = new() { IsFavorite = true, CustomName = "Nom personnalisé", LastLaunched = DateTime.Today } } });
    var restored = store.Load();
    Check(restored.Manual.Count == 1 && restored.View == "Liste" && restored.Preferences["manual:1"].CustomName == "Nom personnalisé" && restored.Preferences["manual:1"].LastLaunched.HasValue, "ajout et préférences après relancement");

    var hashed = Path.Combine(steam, "appcache", "librarycache", "42", "0ccf0dc0a8c4ec078db7ab99ddc820b2fa884441");
    Directory.CreateDirectory(hashed);
    File.WriteAllText(Path.Combine(hashed, "library_capsule.jpg"), "");
    Check(LibraryDiscovery.FindSteamCover(steam, "42")?.EndsWith("library_capsule.jpg") == true, "jaquette Steam au format récent");
    File.WriteAllText(Path.Combine(steam, "appcache", "librarycache", "42", "library_600x900.jpg"), "");
    Check(LibraryDiscovery.FindSteamCover(steam, "42") == Path.Combine(steam, "appcache", "librarycache", "42", "library_600x900.jpg"), "jaquette Steam standard prioritaire");
    Check(LibraryDiscovery.FindSteamCover(steam, "7") is null, "aucune jaquette Steam");

    var detected = new LibraryEntry { Id = "steam:42", ImagePath = "cover.jpg" };
    new EntryPreferences { IsFavorite = true }.ApplyTo(detected);
    Check(detected.ArtworkPath == "cover.jpg" && detected.IsFavorite, "préférence sans image conserve la jaquette détectée");
    new EntryPreferences { ImagePath = "perso.png" }.ApplyTo(detected);
    Check(detected.ArtworkPath == "perso.png" && EntryPreferences.From(detected).ImagePath == "perso.png", "image personnalisée prioritaire et sauvegardée");
    detected.CustomImagePath = null;
    Check(EntryPreferences.From(detected).ImagePath is null && detected.ArtworkPath == "cover.jpg", "jaquette détectée jamais figée dans les préférences");

    var corrupted = new LibraryStore(Path.Combine(root, "corrompu"));
    Directory.CreateDirectory(corrupted.DirectoryPath);
    File.WriteAllText(Path.Combine(corrupted.DirectoryPath, "library.json"), "{ pas du json");
    try { corrupted.Load(); throw new Exception("Erreur de lecture attendue"); }
    catch (InvalidDataException) { Check(Directory.EnumerateFiles(corrupted.DirectoryPath, "library.illisible-*.json").Any(), "préférences illisibles sauvegardées avant remplacement"); }

    Check(new LibraryData().ShowGames && new LibraryData().ShowApps && new LibraryStore(Path.Combine(root, "vide")).Load().ShowApps, "jeux et applications affichés par défaut");

    Check(LanguageChoice.Resolve(null, new System.Globalization.CultureInfo("fr-CA")) == "fr"
        && LanguageChoice.Resolve(null, new System.Globalization.CultureInfo("de-DE")) == "en"
        && LanguageChoice.Resolve("inconnue", new System.Globalization.CultureInfo("fr-FR")) == "fr"
        && LanguageChoice.Resolve("en", new System.Globalization.CultureInfo("fr-FR")) == "en", "LanguageDefaultsToWindowsCulture");

    var languageStore = new LibraryStore(Path.Combine(root, "langue"));
    languageStore.Save(new LibraryData { Language = "fr", View = "Liste" });
    var languageData = languageStore.Load();
    Check(languageData.Language == "fr" && languageData.View == "Liste" && LanguageChoice.Resolve(languageData.Language, new System.Globalization.CultureInfo("en-US")) == "fr", "LanguageChoiceRoundTripsThroughSettings");

    var legacy = new LibraryStore(Path.Combine(root, "ancien"));
    Directory.CreateDirectory(legacy.DirectoryPath);
    File.WriteAllText(Path.Combine(legacy.DirectoryPath, "library.json"), """{ "Manual": [], "Preferences": { "steam:42": { "IsFavorite": true } }, "View": "Liste", "ShowGames": false, "ShowApps": true, "FutureField": 3 }""");
    var legacyData = legacy.Load();
    Check(legacyData.Language is null && legacyData.View == "Liste" && !legacyData.ShowGames && legacyData.Preferences["steam:42"].IsFavorite
        && LanguageChoice.Resolve(legacyData.Language, new System.Globalization.CultureInfo("fr-FR")) == "fr", "LegacySettingsWithoutLanguageLoad");

    var resources = AppContext.BaseDirectory;
    while (!Directory.Exists(Path.Combine(resources, "Launchr", "Resources"))) resources = Path.GetDirectoryName(resources) ?? throw new Exception("Dossier Resources introuvable");
    HashSet<string> Keys(string language) => System.Xml.Linq.XDocument.Load(Path.Combine(resources, "Launchr", "Resources", $"Strings.{language}.xaml")).Descendants()
        .Select(element => (string?)element.Attribute(System.Xml.Linq.XName.Get("Key", "http://schemas.microsoft.com/winfx/2006/xaml"))).OfType<string>().ToHashSet();
    var english = Keys("en");
    var french = Keys("fr");
    Check(english.Count > 0 && english.SetEquals(french), "DictionariesHaveSameKeys" + (english.SetEquals(french) ? "" : " : " + string.Join(", ", english.Except(french).Concat(french.Except(english)))));

    var concurrent = new LibraryStore(Path.Combine(root, "concurrent"));
    var saves = Enumerable.Range(0, 16).Select(index => Task.Run(() => concurrent.Save(new LibraryData { View = index % 2 == 0 ? "Grille" : "Liste", Manual = [new LibraryEntry { Id = "manual:" + index, Name = new string('x', 20000) }] }))).ToArray();
    Task.WaitAll(saves);
    var concurrentData = concurrent.Load();
    var leftovers = Directory.EnumerateFiles(concurrent.DirectoryPath, "*.tmp").Count();
    Directory.CreateDirectory(Path.Combine(root, "bloque", "library.json"));
    var blocked = new LibraryStore(Path.Combine(root, "bloque"));
    var blockedFailed = false;
    try { blocked.Save(new LibraryData()); } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { blockedFailed = true; }
    Check(concurrentData.Manual.Count == 1 && leftovers == 0 && blockedFailed && !Directory.EnumerateFiles(blocked.DirectoryPath, "*.tmp").Any(), "SaveUsesUniqueTempFile");

    var program = Path.Combine(root, "Program Files", "Jeu", "jeu.exe");
    Directory.CreateDirectory(Path.GetDirectoryName(program)!);
    File.WriteAllText(program, "");
    var workFolder = Path.Combine(root, "Dossier de travail");
    Directory.CreateDirectory(workFolder);
    var manualStore = new LibraryStore(Path.Combine(root, "manuel"));
    manualStore.Save(new LibraryData { Manual = [new LibraryEntry { Id = "manual:args", Name = "Jeu", IsManual = true, Target = program, Arguments = "-windowed \"profil 2\"", WorkingDirectory = workFolder }] });
    var manualEntry = manualStore.Load().Manual.Single();
    Check(manualEntry.Arguments == "-windowed \"profil 2\"" && manualEntry.WorkingDirectory == workFolder, "ManualEntryRoundTripsArgumentsAndWorkingDirectory");

    var withFolder = EntryLauncher.CreateStartInfo(manualEntry);
    var withoutFolder = EntryLauncher.CreateStartInfo(new LibraryEntry { Target = program });
    var shortcutInfo = EntryLauncher.CreateStartInfo(new LibraryEntry { LaunchType = "shortcut", Target = program, Arguments = "-ignored", WorkingDirectory = workFolder });
    Check(withFolder.WorkingDirectory == workFolder && withFolder.Arguments == "-windowed \"profil 2\"" && withFolder.FileName == program
        && withoutFolder.WorkingDirectory == Path.GetDirectoryName(program) && withoutFolder.Arguments.Length == 0
        && shortcutInfo.Arguments.Length == 0 && shortcutInfo.WorkingDirectory.Length == 0, "LauncherUsesWorkingDirectoryWhenSet");

    var missingFolder = new LibraryEntry { Target = program, WorkingDirectory = Path.Combine(root, "absent") };
    CoreText.French = true;
    var frenchProblem = EntryLauncher.Problem(missingFolder);
    CoreText.French = false;
    var englishProblem = EntryLauncher.Problem(missingFolder);
    Check(frenchProblem?.Contains("dossier de travail") == true && englishProblem?.Contains("working folder") == true && EntryLauncher.Problem(manualEntry) is null, "LauncherRejectsMissingWorkingDirectory");

    var oldLibrary = new LibraryStore(Path.Combine(root, "ancienne-bibliotheque"));
    Directory.CreateDirectory(oldLibrary.DirectoryPath);
    File.WriteAllText(Path.Combine(oldLibrary.DirectoryPath, "library.json"), $$"""{ "Manual": [ { "Id": "manual:old", "Name": "Ancien", "Source": "manual", "Kind": "Jeu", "LaunchType": "file", "Target": "{{program.Replace("\\", "\\\\")}}", "IsManual": true, "IsFavorite": false } ], "Preferences": {}, "View": "Grille", "ShowGames": true, "ShowApps": true }""");
    var oldEntry = oldLibrary.Load().Manual.Single();
    var oldInfo = EntryLauncher.CreateStartInfo(oldEntry);
    Check(oldEntry.Arguments is null && oldEntry.WorkingDirectory is null && oldEntry.IsGame && oldInfo.WorkingDirectory == Path.GetDirectoryName(program) && oldInfo.Arguments.Length == 0 && EntryLauncher.Problem(oldEntry) is null, "OldLibraryWithoutNewFieldsLoads");

    Directory.CreateDirectory(Path.Combine(secondDisk, "steamapps", "common", "Example Game"));
    var epicManifests = Path.Combine(root, "EpicManifests");
    Directory.CreateDirectory(epicManifests);
    File.Copy(EpicManifest("Example", "Example"), Path.Combine(epicManifests, "valid.item"));
    var battleNetDatabase = Path.Combine(root, "Battle.net", "product.db");
    Directory.CreateDirectory(Path.GetDirectoryName(battleNetDatabase)!);
    File.WriteAllBytes(battleNetDatabase, [.. Install("prometheus", "pro", blizzardGame, true)]);
    var nowhere = new LibraryDiscovery(new DiscoveryLocations([Path.Combine(root, "sans-steam")], Path.Combine(root, "sans-epic"), Path.Combine(root, "sans-bnet", "product.db")));
    var missingSteam = nowhere.ScanSource("Steam", []);
    var missingEpic = nowhere.ScanSource("Epic", []);
    var missingBattleNet = nowhere.ScanSource("BattleNet", []);
    Check(missingSteam.Status == new SourceStatus("Steam", SourceState.NotInstalled, 0, null) && missingSteam.Entries.Count == 0
        && missingEpic.Status.State == SourceState.NotInstalled && missingBattleNet.Status.State == SourceState.NotInstalled, "MissingSteamReportsNotInstalled");

    File.WriteAllText(Path.Combine(epicManifests, "corrupt.item"), "{ pas du json");
    var fixtures = new LibraryDiscovery(new DiscoveryLocations([steam], epicManifests, battleNetDatabase));
    var steamScan = fixtures.ScanSource("Steam", []);
    var epicScan = fixtures.ScanSource("Epic", []);
    var battleNetScan = fixtures.ScanSource("BattleNet", []);
    Check(epicScan.Status.State == SourceState.Error && epicScan.Status.Count == 1 && epicScan.Entries.Count == 1 && epicScan.Status.Detail?.Contains("corrupt.item") == true
        && steamScan.Status == new SourceStatus("Steam", SourceState.Found, 1, null) && steamScan.Entries.Single().Target == "42"
        && battleNetScan.Status == new SourceStatus("BattleNet", SourceState.Found, 1, null), "CorruptManifestReportsError");

    var oldSteam = new LibraryEntry { Id = "steam:7", Name = "Ancien jeu", Source = "Steam", Kind = "Jeu", LaunchType = "steam", Target = "7" };
    var keptEpic = new LibraryEntry { Id = "epic:Other", Name = "Autre", Source = "Epic Games", Kind = "Jeu", LaunchType = "epic", Target = "ns:item:Other" };
    var keptApp = new LibraryEntry { Id = "app:Notepad", Name = "Bloc-notes", Source = "Windows", LaunchType = "app", Target = "Notepad" };
    var merged = LibraryDiscovery.Merge([oldSteam, keptEpic, keptApp], steamScan);
    Check(merged.Contains(keptEpic) && merged.Contains(keptApp) && !merged.Contains(oldSteam) && merged.Count(entry => entry.Source == "Steam") == 1
        && merged.Single(entry => entry.Source == "Steam").Target == "42", "RefreshSingleSourceKeepsOtherEntries");

    var exportFolder = Path.Combine(root, "licences exportées");
    (string, Func<Stream>)[] notices = [("NOTICES.txt", () => new MemoryStream("licence"u8.ToArray())), ("README.md", () => new MemoryStream("guide"u8.ToArray()))];
    NoticeExport.Export(notices, exportFolder);
    var refused = false;
    try { NoticeExport.Export([("NEW.txt", () => new MemoryStream("x"u8.ToArray())), ("README.md", () => new MemoryStream("écrasé"u8.ToArray()))], exportFolder); }
    catch (IOException) { refused = true; }
    Check(File.ReadAllText(Path.Combine(exportFolder, "NOTICES.txt")) == "licence" && refused && File.ReadAllText(Path.Combine(exportFolder, "README.md")) == "guide"
        && !File.Exists(Path.Combine(exportFolder, "NEW.txt")), "ExportLicensesRefusesToOverwrite");
    Console.WriteLine($"{passed} tests réussis.");
}
finally { Directory.Delete(root, true); }