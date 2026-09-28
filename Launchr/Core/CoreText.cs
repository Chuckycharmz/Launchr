namespace Launchr.Core;

// Langue des messages du noyau, qui reste sans dépendance WPF pour les tests.
public static class CoreText
{
    public static bool French { get; set; }

    internal static string Pick(string english, string french) => French ? french : english;
}
