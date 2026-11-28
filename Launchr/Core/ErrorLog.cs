namespace Launchr.Core;

// Journal local des détails techniques : l'interface n'affiche que des messages localisés.
public static class ErrorLog
{
    private const long MaxLength = 1024 * 1024;
    private static readonly object Gate = new();

    public static string DefaultDirectory => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Launchr");
    public static string FilePath(string? directory = null) => Path.Combine(directory ?? DefaultDirectory, "launchr.log");

    public static void Write(string context, Exception error, string? directory = null) => Write(context, error.ToString(), directory);

    public static void Write(string context, string detail, string? directory = null)
    {
        var path = FilePath(directory);
        lock (Gate)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                if (File.Exists(path) && new FileInfo(path).Length > MaxLength) File.Move(path, path + ".old", true);
                File.AppendAllText(path, $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {context}{Environment.NewLine}{detail}{Environment.NewLine}{Environment.NewLine}");
            }
            // Le journal est secondaire : son échec ne doit jamais masquer l'erreur d'origine.
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        }
    }
}
