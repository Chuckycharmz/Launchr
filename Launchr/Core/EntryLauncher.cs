using System.Diagnostics;

namespace Launchr.Core;

public static class EntryLauncher
{
    public static void Launch(LibraryEntry entry)
    {
        if (entry.LaunchType is "file" or "shortcut" && !File.Exists(entry.Target))
            throw new FileNotFoundException(CoreText.Pick("The file or shortcut no longer exists. Edit the entry or refresh the library.", "Le fichier ou raccourci n'existe plus. Modifiez l'entrée ou actualisez la bibliothèque."), entry.Target);

        ProcessStartInfo info = entry.LaunchType switch
        {
            "app" => AppStart(entry.Target),
            "steam" => SteamStart(entry.Target),
            "epic" => EpicStart(entry.Target),
            _ => new ProcessStartInfo(entry.Target)
        };
        info.UseShellExecute = true;
        if (entry.LaunchType == "file") info.WorkingDirectory = Path.GetDirectoryName(entry.Target) ?? "";
        if (Process.Start(info) is null) throw new InvalidOperationException(CoreText.Pick("Windows couldn't start this item.", "Windows n'a pas pu démarrer cet élément."));
    }

    private static ProcessStartInfo SteamStart(string id)
    {
        if (!System.Text.RegularExpressions.Regex.IsMatch(id, "^\\d+$")) throw new InvalidDataException(CoreText.Pick("Invalid Steam ID.", "Identifiant Steam non valide."));
        var steam = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam")?.GetValue("SteamExe")?.ToString();
        if (string.IsNullOrWhiteSpace(steam) || !File.Exists(steam)) throw new FileNotFoundException(CoreText.Pick("Steam is no longer installed or its path is no longer valid.", "Steam n'est plus installé ou son chemin n'est plus valide."));
        var info = new ProcessStartInfo(steam);
        info.ArgumentList.Add("-applaunch");
        info.ArgumentList.Add(id);
        return info;
    }

    private static ProcessStartInfo EpicStart(string id)
    {
        if (!System.Text.RegularExpressions.Regex.IsMatch(id, "^[A-Za-z0-9._-]+:[A-Za-z0-9._-]+:[A-Za-z0-9._-]+$")) throw new InvalidDataException(CoreText.Pick("Invalid Epic Games ID.", "Identifiant Epic Games non valide."));
        return new ProcessStartInfo(LibraryDiscovery.EpicUri + Uri.EscapeDataString(id) + "?action=launch&silent=true");
    }

    private static ProcessStartInfo AppStart(string id)
    {
        if (string.IsNullOrWhiteSpace(id) || id.IndexOfAny(['\r', '\n', '"']) >= 0) throw new InvalidDataException(CoreText.Pick("Invalid app ID.", "Identifiant d'application non valide."));
        var info = new ProcessStartInfo("explorer.exe");
        info.ArgumentList.Add(@"shell:AppsFolder\" + id);
        return info;
    }
}