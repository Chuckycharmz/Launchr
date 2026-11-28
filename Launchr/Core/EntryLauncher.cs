using System.Diagnostics;

namespace Launchr.Core;

public static class EntryLauncher
{
    public static void Launch(LibraryEntry entry)
    {
        if (entry.LaunchType is "file" or "shortcut" && !File.Exists(entry.Target))
            throw CoreText.UserFacing(new FileNotFoundException(TargetMissing, entry.Target));
        if (Problem(entry) is { } problem) throw CoreText.UserFacing(new DirectoryNotFoundException(problem));
        if (Process.Start(CreateStartInfo(entry)) is null) throw CoreText.UserFacing(new InvalidOperationException(CoreText.Pick("Windows couldn't start this item.", "Windows n'a pas pu démarrer cet élément.")));
    }

    // Vérifications préalables, avec un message localisé plutôt qu'une exception.
    public static string? Problem(LibraryEntry entry)
    {
        if (entry.LaunchType is "file" or "shortcut" && !File.Exists(entry.Target)) return TargetMissing;
        if (entry.LaunchType == "file" && !string.IsNullOrWhiteSpace(entry.WorkingDirectory) && !Directory.Exists(entry.WorkingDirectory))
            return CoreText.Pick($"The working folder no longer exists: {entry.WorkingDirectory}. Edit the entry to choose another one.",
                $"Le dossier de travail n'existe plus : {entry.WorkingDirectory}. Modifiez l'entrée pour en choisir un autre.");
        return null;
    }

    public static ProcessStartInfo CreateStartInfo(LibraryEntry entry)
    {
        ProcessStartInfo info = entry.LaunchType switch
        {
            "app" => AppStart(entry.Target),
            "steam" => SteamStart(entry.Target),
            "epic" => EpicStart(entry.Target),
            "battlenet" => BattleNetStart(entry.Target),
            _ => new ProcessStartInfo(entry.Target)
        };
        info.UseShellExecute = true;
        // Les raccourcis .lnk gardent leurs propres arguments et dossier de travail.
        if (entry.LaunchType == "file")
        {
            info.WorkingDirectory = string.IsNullOrWhiteSpace(entry.WorkingDirectory) ? Path.GetDirectoryName(entry.Target) ?? "" : entry.WorkingDirectory;
            if (!string.IsNullOrWhiteSpace(entry.Arguments)) info.Arguments = entry.Arguments.Trim();
        }
        return info;
    }

    private static string TargetMissing => CoreText.Pick("The file or shortcut no longer exists. Edit the entry or refresh the library.", "Le fichier ou raccourci n'existe plus. Modifiez l'entrée ou actualisez la bibliothèque.");

    private static ProcessStartInfo SteamStart(string id)
    {
        if (!System.Text.RegularExpressions.Regex.IsMatch(id, "^\\d+$")) throw CoreText.UserFacing(new InvalidDataException(CoreText.Pick("Invalid Steam ID.", "Identifiant Steam non valide.")));
        var steam = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam")?.GetValue("SteamExe")?.ToString();
        if (string.IsNullOrWhiteSpace(steam) || !File.Exists(steam)) throw CoreText.UserFacing(new FileNotFoundException(CoreText.Pick("Steam is no longer installed or its path is no longer valid.", "Steam n'est plus installé ou son chemin n'est plus valide.")));
        var info = new ProcessStartInfo(steam);
        info.ArgumentList.Add("-applaunch");
        info.ArgumentList.Add(id);
        return info;
    }

    private static ProcessStartInfo EpicStart(string id)
    {
        if (!System.Text.RegularExpressions.Regex.IsMatch(id, "^[A-Za-z0-9._-]+:[A-Za-z0-9._-]+:[A-Za-z0-9._-]+$")) throw CoreText.UserFacing(new InvalidDataException(CoreText.Pick("Invalid Epic Games ID.", "Identifiant Epic Games non valide.")));
        return new ProcessStartInfo(LibraryDiscovery.EpicUri + Uri.EscapeDataString(id) + "?action=launch&silent=true");
    }

    private static ProcessStartInfo BattleNetStart(string code)
    {
        if (!System.Text.RegularExpressions.Regex.IsMatch(code, "^[A-Za-z0-9_]+$")) throw CoreText.UserFacing(new InvalidDataException(CoreText.Pick("Invalid Battle.net game code.", "Code de jeu Battle.net non valide.")));
        using var key = Microsoft.Win32.RegistryKey.OpenBaseKey(Microsoft.Win32.RegistryHive.LocalMachine, Microsoft.Win32.RegistryView.Registry32)
            .OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\Battle.net");
        var folder = key?.GetValue("InstallLocation")?.ToString();
        if (string.IsNullOrWhiteSpace(folder)) folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Battle.net");
        var client = Path.Combine(folder, "Battle.net.exe");
        if (!File.Exists(client)) throw CoreText.UserFacing(new FileNotFoundException(CoreText.Pick("Battle.net is no longer installed or its path is no longer valid.", "Battle.net n'est plus installé ou son chemin n'est plus valide.")));
        return new ProcessStartInfo(client, $"--exec=\"launch {code}\"");
    }

    private static ProcessStartInfo AppStart(string id)
    {
        if (string.IsNullOrWhiteSpace(id) || id.IndexOfAny(['\r', '\n', '"']) >= 0) throw CoreText.UserFacing(new InvalidDataException(CoreText.Pick("Invalid app ID.", "Identifiant d'application non valide.")));
        var info = new ProcessStartInfo("explorer.exe");
        info.ArgumentList.Add(@"shell:AppsFolder\" + id);
        return info;
    }
}