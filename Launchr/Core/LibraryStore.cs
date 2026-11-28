using System.Text.Json;

namespace Launchr.Core;

public sealed class LibraryStore(string? directory = null)
{
    public string DirectoryPath { get; } = directory ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Launchr");
    private string DataPath => Path.Combine(DirectoryPath, "library.json");

    public LibraryData Load()
    {
        if (!File.Exists(DataPath)) return new LibraryData();
        try
        {
            return Read(DataPath);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            var backup = Path.Combine(DirectoryPath, $"library.illisible-{DateTime.Now:yyyyMMdd-HHmmss}.json");
            try { File.Copy(DataPath, backup, true); }
            catch (Exception copyError) when (copyError is IOException or UnauthorizedAccessException) { backup = DataPath; }
            throw CoreText.UserFacing(new InvalidDataException(CoreText.Pick($"Your preferences couldn't be read. A copy was kept in {backup}.", $"Vos préférences n'ont pas pu être lues. Une copie a été conservée dans {backup}."), ex));
        }
    }

    private static LibraryData Read(string path)
    {
        var data = JsonSerializer.Deserialize<LibraryData>(File.ReadAllText(path)) ?? new LibraryData();
        data.Manual ??= [];
        data.Preferences = new Dictionary<string, EntryPreferences>(data.Preferences ?? [], StringComparer.OrdinalIgnoreCase);
        return data;
    }

    // Un seul enregistrement à la fois dans ce processus ; le nom temporaire unique protège aussi d'une autre instance.
    private static readonly object SaveGate = new();

    public void Save(LibraryData data)
    {
        var json = JsonSerializer.Serialize(data, new JsonSerializerOptions { WriteIndented = true });
        lock (SaveGate)
        {
            Directory.CreateDirectory(DirectoryPath);
            var temporary = Path.Combine(DirectoryPath, $"library.json.{Guid.NewGuid():N}.tmp");
            try
            {
                File.WriteAllText(temporary, json);
                File.Move(temporary, DataPath, true);
            }
            catch
            {
                try { File.Delete(temporary); }
                catch (Exception cleanup) when (cleanup is IOException or UnauthorizedAccessException) { }
                throw;
            }
        }
    }

    public string CopyImage(string file)
    {
        var folder = Path.Combine(DirectoryPath, "images");
        Directory.CreateDirectory(folder);
        var destination = Path.Combine(folder, Guid.NewGuid().ToString("N") + Path.GetExtension(file));
        File.Copy(file, destination);
        return destination;
    }
}