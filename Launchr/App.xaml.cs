using System.Globalization;
using System.Windows;
using Launchr.Core;

namespace Launchr;

public partial class App : Application
{
    private const string NoticePrefix = "Launchr.Notices.";

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        if (e.Args.Length > 0 && e.Args[0] == "--export-licenses")
        {
            Shutdown(ExportLicenses(e.Args.Length == 2 ? e.Args[1] : null));
            return;
        }
        MainWindow = new MainWindow();
        MainWindow.Show();
    }

    // Sans console (WinExe) : le résultat passe par le code de sortie ; les messages vont sur stderr si elle est redirigée.
    private static int ExportLicenses(string? folder)
    {
        CoreText.French = LanguageChoice.Resolve(null, CultureInfo.CurrentUICulture) == LanguageChoice.French;
        if (string.IsNullOrWhiteSpace(folder))
        {
            Console.Error.WriteLine(CoreText.French ? "Utilisation : Launchr.exe --export-licenses <dossier>" : "Usage: Launchr.exe --export-licenses <folder>");
            return 2;
        }
        try
        {
            var assembly = typeof(App).Assembly;
            var notices = assembly.GetManifestResourceNames().Where(name => name.StartsWith(NoticePrefix, StringComparison.Ordinal)).Order(StringComparer.Ordinal)
                .Select(name => (name[NoticePrefix.Length..], (Func<Stream>)(() => assembly.GetManifestResourceStream(name)!))).ToList();
            NoticeExport.Export(notices, folder);
            return 0;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            Console.Error.WriteLine(ex.Message);
            return 1;
        }
    }
}