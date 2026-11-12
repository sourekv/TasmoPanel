using System.Windows;
using System.Windows.Controls;

namespace TasmoPanel.Views;

/// <summary>
/// Lays out the device cards left to right in rows like a <see cref="WrapPanel"/>, but a child with
/// <see cref="BreakBeforeProperty"/> set always starts a new row (a row break chosen by the user).
/// </summary>
public sealed class CardWrapPanel : Panel
{
    public static readonly DependencyProperty BreakBeforeProperty = DependencyProperty.RegisterAttached(
        "BreakBefore", typeof(bool), typeof(CardWrapPanel),
        new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsParentMeasure | FrameworkPropertyMetadataOptions.AffectsParentArrange));

    public static bool GetBreakBefore(DependencyObject element) => (bool)element.GetValue(BreakBeforeProperty);
    public static void SetBreakBefore(DependencyObject element, bool value) => element.SetValue(BreakBeforeProperty, value);

    protected override Size MeasureOverride(Size available)
    {
        var child = new Size(double.PositiveInfinity, double.PositiveInfinity);
        foreach (UIElement element in InternalChildren) element.Measure(child);
        return Layout(available.Width, arrange: false);
    }

    protected override Size ArrangeOverride(Size final)
    {
        Layout(final.Width, arrange: true);
        return final;
    }

    /// <summary>Places the children row by row; returns the size of all rows.</summary>
    private Size Layout(double width, bool arrange)
    {
        double x = 0, y = 0, rowHeight = 0, maxWidth = 0;
        var row = new List<UIElement>();

        void FinishRow()
        {
            if (arrange)
            {
                double left = 0;
                foreach (var e in row)
                {
                    e.Arrange(new Rect(left, y, e.DesiredSize.Width, rowHeight));
                    left += e.DesiredSize.Width;
                }
            }
            maxWidth = Math.Max(maxWidth, x);
            y += rowHeight;
            x = rowHeight = 0;
            row.Clear();
        }

        foreach (UIElement element in InternalChildren)
        {
            if (element.Visibility == Visibility.Collapsed) continue;
            var size = element.DesiredSize;
            if (row.Count > 0 && (GetBreakBefore(element) || x + size.Width > width)) FinishRow();
            row.Add(element);
            x += size.Width;
            rowHeight = Math.Max(rowHeight, size.Height);
        }
        if (row.Count > 0) FinishRow();
        return new Size(double.IsInfinity(width) ? maxWidth : Math.Min(maxWidth, width), y);
    }
}
