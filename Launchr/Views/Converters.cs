using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;

namespace Launchr.Views;

public sealed class BooleanVisibilityConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) => value is true ? Visibility.Visible : Visibility.Collapsed;
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();
}

public sealed class InverseVisibilityConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) => value is true ? Visibility.Collapsed : Visibility.Visible;
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();
}

public sealed class InverseBooleanConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) => value is not true;
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => value is not true;
}

public sealed class IconKeyConverter : IValueConverter
{
    public object? Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is string key ? Application.Current.TryFindResource("Icon." + key) as Geometry : null;
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();
}

public sealed class EntryMetaConverter : IMultiValueConverter
{
    public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
    {
        var source = Loc.Source(values.Length > 0 ? values[0] as string ?? "" : "");
        var meta = values.Length > 1 && values[1] is DateTime launched ? source + " · " + RelativeTimeConverter.Format(launched, DateTime.Now) : source;
        return parameter as string == "upper" ? meta.ToUpper(Loc.Culture) : meta;
    }

    public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture) => throw new NotSupportedException();
}

public sealed class UpperCaseConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) => (value?.ToString() ?? "").ToUpper(Loc.Culture);
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();
}

public sealed class SourceLabelConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) => Loc.Source(value as string ?? "");
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();
}

// Le paramètre est la clé d'un texte de ressources contenant {0}.
public sealed class LocalizedFormatConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) => Loc.Format(parameter as string ?? "{0}", value);
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();
}

public sealed class RelativeTimeConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) => Format(value as DateTime?, DateTime.Now);
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();

    public static string Format(DateTime? launched, DateTime now)
    {
        if (launched is not DateTime date) return Loc.Get("Time.Never");
        var days = (now.Date - date.Date).Days;
        return days switch
        {
            <= 0 => Loc.Get("Time.Today"),
            1 => Loc.Get("Time.Yesterday"),
            < 7 => Loc.Format("Time.Days", days),
            < 30 => days / 7 == 1 ? Loc.Get("Time.Week") : Loc.Format("Time.Weeks", days / 7),
            _ => Loc.Format("Time.On", date.ToString(Loc.Get("Time.DateFormat"), Loc.Culture))
        };
    }
}
