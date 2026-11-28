using System.Globalization;

namespace Launchr.Core;

public static class LanguageChoice
{
    public const string French = "fr";
    public const string English = "en";

    // Une valeur enregistrée inconnue (ou absente des anciennes versions) retombe sur la langue de Windows.
    public static string Resolve(string? saved, CultureInfo windowsCulture) => saved switch
    {
        French or English => saved,
        _ => windowsCulture.TwoLetterISOLanguageName == French ? French : English
    };
}
