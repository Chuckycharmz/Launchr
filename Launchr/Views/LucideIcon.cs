using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace Launchr.Views;

public sealed class LucideIcon : Control
{
    public static readonly DependencyProperty IconProperty = DependencyProperty.Register(nameof(Icon), typeof(Geometry), typeof(LucideIcon));
    public static readonly DependencyProperty StrokeThicknessProperty = DependencyProperty.Register(nameof(StrokeThickness), typeof(double), typeof(LucideIcon), new PropertyMetadata(2.0));
    public static readonly DependencyProperty FilledProperty = DependencyProperty.Register(nameof(Filled), typeof(bool), typeof(LucideIcon));
    public static readonly DependencyProperty SpinProperty = DependencyProperty.Register(nameof(Spin), typeof(bool), typeof(LucideIcon), new PropertyMetadata(false, (d, e) => ((LucideIcon)d).UpdateSpin((bool)e.NewValue)));

    private readonly RotateTransform rotation = new();

    public LucideIcon()
    {
        RenderTransformOrigin = new Point(0.5, 0.5);
        RenderTransform = rotation;
    }

    public Geometry? Icon { get => (Geometry?)GetValue(IconProperty); set => SetValue(IconProperty, value); }
    public double StrokeThickness { get => (double)GetValue(StrokeThicknessProperty); set => SetValue(StrokeThicknessProperty, value); }
    public bool Filled { get => (bool)GetValue(FilledProperty); set => SetValue(FilledProperty, value); }
    public bool Spin { get => (bool)GetValue(SpinProperty); set => SetValue(SpinProperty, value); }

    private void UpdateSpin(bool spin)
    {
        if (spin) rotation.BeginAnimation(RotateTransform.AngleProperty, new DoubleAnimation(0, 360, TimeSpan.FromSeconds(0.9)) { RepeatBehavior = RepeatBehavior.Forever });
        else rotation.BeginAnimation(RotateTransform.AngleProperty, null);
    }
}
