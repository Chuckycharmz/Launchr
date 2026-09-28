using System.Windows;
using System.Windows.Media;

namespace Launchr.Views;

public static class Ui
{
    public static readonly DependencyProperty IconProperty = DependencyProperty.RegisterAttached("Icon", typeof(Geometry), typeof(Ui), new FrameworkPropertyMetadata(null));
    public static readonly DependencyProperty IconFilledProperty = DependencyProperty.RegisterAttached("IconFilled", typeof(bool), typeof(Ui), new FrameworkPropertyMetadata(false));
    public static readonly DependencyProperty IconSpinProperty = DependencyProperty.RegisterAttached("IconSpin", typeof(bool), typeof(Ui), new FrameworkPropertyMetadata(false));
    public static readonly DependencyProperty IconSizeProperty = DependencyProperty.RegisterAttached("IconSize", typeof(double), typeof(Ui), new FrameworkPropertyMetadata(16.0));
    public static readonly DependencyProperty CornerRadiusProperty = DependencyProperty.RegisterAttached("CornerRadius", typeof(CornerRadius), typeof(Ui), new FrameworkPropertyMetadata(new CornerRadius(10)));
    public static readonly DependencyProperty HoverBackgroundProperty = DependencyProperty.RegisterAttached("HoverBackground", typeof(Brush), typeof(Ui), new FrameworkPropertyMetadata(null));

    public static Geometry? GetIcon(DependencyObject element) => (Geometry?)element.GetValue(IconProperty);
    public static void SetIcon(DependencyObject element, Geometry? value) => element.SetValue(IconProperty, value);
    public static bool GetIconFilled(DependencyObject element) => (bool)element.GetValue(IconFilledProperty);
    public static void SetIconFilled(DependencyObject element, bool value) => element.SetValue(IconFilledProperty, value);
    public static bool GetIconSpin(DependencyObject element) => (bool)element.GetValue(IconSpinProperty);
    public static void SetIconSpin(DependencyObject element, bool value) => element.SetValue(IconSpinProperty, value);
    public static double GetIconSize(DependencyObject element) => (double)element.GetValue(IconSizeProperty);
    public static void SetIconSize(DependencyObject element, double value) => element.SetValue(IconSizeProperty, value);
    public static CornerRadius GetCornerRadius(DependencyObject element) => (CornerRadius)element.GetValue(CornerRadiusProperty);
    public static void SetCornerRadius(DependencyObject element, CornerRadius value) => element.SetValue(CornerRadiusProperty, value);
    public static Brush? GetHoverBackground(DependencyObject element) => (Brush?)element.GetValue(HoverBackgroundProperty);
    public static void SetHoverBackground(DependencyObject element, Brush? value) => element.SetValue(HoverBackgroundProperty, value);
}
