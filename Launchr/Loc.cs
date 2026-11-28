using System.Globalization;
using System.Windows;
using Launchr.Core;

namespace Launchr;

public static class Loc
{
    // Valeur « fr » ou « en » ; le dictionnaire anglais est chargé par défaut dans App.xaml.
    public static string Current { get; private set; } = LanguageChoice.English;
    public static bool IsFrench => Current == LanguageChoice.French;
    public static CultureInfo Culture => CultureInfo.GetCultureInfo(IsFrench ? "fr-FR" : "en-US");

    public static void Apply(string language)
    {
        if (language is not (LanguageChoice.French or LanguageChoice.English)) throw new ArgumentOutOfRangeException(nameof(language), language, null);
        if (language == Current) return;
        var dictionaries = Application.Current.Resources.MergedDictionaries;
        var index = dictionaries.ToList().FindIndex(d => d.Source?.OriginalString.Contains("Strings.") == true);
        var strings = new ResourceDictionary { Source = new Uri($"pack://application:,,,/Resources/Strings.{language}.xaml") };
        if (index < 0) dictionaries.Insert(0, strings); else dictionaries[index] = strings;
        Current = language;
        CoreText.French = IsFrench;
    }

    public static string Get(string key) => Application.Current?.TryFindResource(key) as string ?? key;
    public static string Format(string key, params object?[] args) => string.Format(Culture, Get(key), args);
    public static string Count(int count) => Format(count == 1 || (IsFrench && count == 0) ? "Count.One" : "Count.Many", count);
    public static string Source(string id) => id == LibraryEntry.ManualSource ? Get("Source.Manual") : id;
}