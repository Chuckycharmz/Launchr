namespace Launchr.Core;

// Langue des messages du noyau, qui reste sans dépendance WPF pour les tests.
public static class CoreText
{
    public static bool French { get; set; }

    private const string UserFacingKey = "Launchr.UserFacing";

    internal static string Pick(string english, string french) => French ? french : english;

    // Marque une exception dont le message est déjà localisé et peut être montré tel quel.
    internal static T UserFacing<T>(T error) where T : Exception
    {
        error.Data[UserFacingKey] = true;
        return error;
    }

    public static bool IsUserFacing(Exception error) => error.Data.Contains(UserFacingKey);
}
