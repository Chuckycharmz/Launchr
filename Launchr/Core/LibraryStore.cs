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

    public void Save(LibraryData data)
    {
        Directory.CreateDirectory(DirectoryPath);
        var temporary = DataPath + ".tmp";
        File.WriteAllText(temporary, JsonSerializer.Serialize(data, new JsonSerializerOptions { WriteIndented = true }));
        File.Move(temporary, DataPath, true);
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