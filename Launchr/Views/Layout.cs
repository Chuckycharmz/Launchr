using System.Windows;
using System.Windows.Controls;

namespace Launchr.Views;

// Répartit les cartes sur toute la largeur disponible en ajustant leur taille plutôt qu'en laissant un vide à droite.
public sealed class AdaptiveGrid : Panel
{
    public static readonly DependencyProperty MinItemWidthProperty = DependencyProperty.Register(nameof(MinItemWidth), typeof(double), typeof(AdaptiveGrid), new FrameworkPropertyMetadata(168.0, FrameworkPropertyMetadataOptions.AffectsMeasure));
    public static readonly DependencyProperty ColumnGapProperty = DependencyProperty.Register(nameof(ColumnGap), typeof(double), typeof(AdaptiveGrid), new FrameworkPropertyMetadata(18.0, FrameworkPropertyMetadataOptions.AffectsMeasure));
    public static readonly DependencyProperty RowGapProperty = DependencyProperty.Register(nameof(RowGap), typeof(double), typeof(AdaptiveGrid), new FrameworkPropertyMetadata(20.0, FrameworkPropertyMetadataOptions.AffectsMeasure));

    public double MinItemWidth { get => (double)GetValue(MinItemWidthProperty); set => SetValue(MinItemWidthProperty, value); }
    public double ColumnGap { get => (double)GetValue(ColumnGapProperty); set => SetValue(ColumnGapProperty, value); }
    public double RowGap { get => (double)GetValue(RowGapProperty); set => SetValue(RowGapProperty, value); }

    private (int Columns, double ItemWidth) Layout(double width)
    {
        if (double.IsInfinity(width) || width <= 0) width = MinItemWidth * Math.Max(1, InternalChildren.Count) + ColumnGap * Math.Max(0, InternalChildren.Count - 1);
        var columns = Math.Max(1, (int)((width + ColumnGap) / (MinItemWidth + ColumnGap)));
        return (columns, Math.Max(0, (width - ColumnGap * (columns - 1)) / columns));
    }

    protected override Size MeasureOverride(Size available)
    {
        var (columns, itemWidth) = Layout(available.Width);
        double height = 0, rowHeight = 0;
        for (var index = 0; index < InternalChildren.Count; index++)
        {
            var child = InternalChildren[index];
            child.Measure(new Size(itemWidth, double.PositiveInfinity));
            rowHeight = Math.Max(rowHeight, child.DesiredSize.Height);
            if (index % columns != columns - 1 && index != InternalChildren.Count - 1) continue;
            height += rowHeight + (index == InternalChildren.Count - 1 ? 0 : RowGap);
            rowHeight = 0;
        }
        var width = double.IsInfinity(available.Width) ? columns * itemWidth + (columns - 1) * ColumnGap : available.Width;
        return new Size(width, height);
    }

    protected override Size ArrangeOverride(Size final)
    {
        var (columns, itemWidth) = Layout(final.Width);
        double y = 0;
        for (var start = 0; start < InternalChildren.Count; start += columns)
        {
            var end = Math.Min(start + columns, InternalChildren.Count);
            double rowHeight = 0;
            for (var index = start; index < end; index++) rowHeight = Math.Max(rowHeight, InternalChildren[index].DesiredSize.Height);
            for (var index = start; index < end; index++)
                InternalChildren[index].Arrange(new Rect((index - start) * (itemWidth + ColumnGap), y, itemWidth, rowHeight));
            y += rowHeight + RowGap;
        }
        return final;
    }
}

public sealed class AspectBox : Decorator
{
    public static readonly DependencyProperty RatioProperty = DependencyProperty.Register(nameof(Ratio), typeof(double), typeof(AspectBox), new FrameworkPropertyMetadata(4.0 / 3.0, FrameworkPropertyMetadataOptions.AffectsMeasure));

    public double Ratio { get => (double)GetValue(RatioProperty); set => SetValue(RatioProperty, value); }

    protected override Size MeasureOverride(Size constraint)
    {
        var width = double.IsInfinity(constraint.Width) ? 172 : constraint.Width;
        var size = new Size(width, width * Ratio);
        Child?.Measure(size);
        return size;
    }

    protected override Size ArrangeOverride(Size arrangeSize)
    {
        var size = new Size(arrangeSize.Width, arrangeSize.Width * Ratio);
        Child?.Arrange(new Rect(size));
        return size;
    }
}
