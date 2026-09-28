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

    one.IsFavorite = true;
    one.LastLaunched = DateTime.Today;
    Check(LibraryQuery.Filter([one, distinct], "a", null, Sections.Favorites, false).SequenceEqual([one]), "recherche et favoris");
    Check(LibraryQuery.Filter([one, distinct], "", null, Sections.Recent, true).SequenceEqual([one]), "récents");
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
    Console.WriteLine($"{passed} tests réussis.");
}
finally { Directory.Delete(root, true); }