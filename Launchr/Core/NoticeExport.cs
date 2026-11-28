namespace Launchr.Core;

// Extraction des licences et du guide intégrés à l'EXE (option --export-licenses).
public static class NoticeExport
{
    public static void Export(IReadOnlyList<(string Name, Func<Stream> Open)> files, string folder)
    {
        var target = Path.GetFullPath(folder);
        var existing = files.Select(file => Path.Combine(target, file.Name)).Where(path => File.Exists(path) || Directory.Exists(path)).ToList();
        // Rien n'est écrit si un seul fichier existe déjà : on ne remplace jamais un fichier de l'utilisateur.
        if (existing.Count > 0)
            throw new IOException(CoreText.Pick($"Nothing was exported: these files already exist: {string.Join(", ", existing)}",
                $"Rien n'a été exporté : ces fichiers existent déjà : {string.Join(", ", existing)}"));
        Directory.CreateDirectory(target);
        foreach (var (name, open) in files)
        {
            using var source = open();
            using var output = new FileStream(Path.Combine(target, name), FileMode.CreateNew, FileAccess.Write);
            source.CopyTo(output);
        }
    }
}
