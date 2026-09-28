using System.Globalization;
using System.Windows;
using Launchr.Core;

namespace Launchr;

// La langue n'est jamais enregistrée : l'application démarre toujours en anglais.
public static class Loc
{
    public static bool IsFrench { get; private set; }
    public static CultureInfo Culture => CultureInfo.GetCultureInfo(IsFrench ? "fr-FR" : "en-US");

    public static void SetFrench(bool french)
    {
        if (french == IsFrench) return;
        var dictionaries = Application.Current.Resources.MergedDictionaries;
        var index = dictionaries.ToList().FindIndex(d => d.Source?.OriginalString.Contains("Strings.") == true);
        var strings = new ResourceDictionary { Source = new Uri($"pack://application:,,,/Resources/Strings.{(french ? "fr" : "en")}.xaml") };
        if (index < 0) dictionaries.Insert(0, strings); else dictionaries[index] = strings;
        IsFrench = french;
        CoreText.French = french;
    }

    public static string Get(string key) => Application.Current?.TryFindResource(key) as string ?? key;
    public static string Format(string key, params object?[] args) => string.Format(Culture, Get(key), args);
    public static string Count(int count) => Format(count == 1 || (IsFrench && count == 0) ? "Count.One" : "Count.Many", count);
    public static string Source(string id) => id == LibraryEntry.ManualSource ? Get("Source.Manual") : id;
}
