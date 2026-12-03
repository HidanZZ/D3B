using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace D3B.App.Controls;

/// <summary>A small line of values over time, the latest on the right, its area shaded under it: the magic pool after each rune (D606).</summary>
internal sealed class Sparkline : Control
{
    /// <summary>Defines the <see cref="Values"/> property.</summary>
    public static readonly StyledProperty<IReadOnlyList<double>?> ValuesProperty = AvaloniaProperty.Register<Sparkline, IReadOnlyList<double>?>(nameof(Values));

    /// <summary>Defines the <see cref="Stroke"/> property.</summary>
    public static readonly StyledProperty<IBrush?> StrokeProperty = AvaloniaProperty.Register<Sparkline, IBrush?>(nameof(Stroke));

    /// <summary>Defines the <see cref="Area"/> property.</summary>
    public static readonly StyledProperty<IBrush?> AreaProperty = AvaloniaProperty.Register<Sparkline, IBrush?>(nameof(Area));

    /// <summary>Gets or sets the values, the oldest first.</summary>
    public IReadOnlyList<double>? Values
    {
        get => GetValue(ValuesProperty);
        set => SetValue(ValuesProperty, value);
    }

    /// <summary>Gets or sets the line's brush.</summary>
    public IBrush? Stroke
    {
        get => GetValue(StrokeProperty);
        set => SetValue(StrokeProperty, value);
    }

    /// <summary>Gets or sets the brush of the area under the line.</summary>
    public IBrush? Area
    {
        get => GetValue(AreaProperty);
        set => SetValue(AreaProperty, value);
    }

    static Sparkline()
    {
        AffectsRender<Sparkline>(ValuesProperty, StrokeProperty, AreaProperty);
    }

    /// <inheritdoc/>
    public override void Render(DrawingContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        if (Values is not { Count: > 1 } values)
            return;

        // From 0 to the highest value, so that a pool spent reads as a line down to the bottom.
        var highest = Math.Max(values.Max(), 0.01);
        var width = Bounds.Width;
        var height = Bounds.Height - 2;
        var step = width / (values.Count - 1);
        var points = values.Select((value, index) => new Point(index * step, 1 + (height * (1 - (Math.Max(value, 0) / highest))))).ToList();
        var line = new StreamGeometry();
        var area = new StreamGeometry();

        using (var geometry = line.Open())
        {
            geometry.BeginFigure(points[0], false);

            foreach (var point in points.Skip(1))
                geometry.LineTo(point);

            geometry.EndFigure(false);
        }

        using (var geometry = area.Open())
        {
            geometry.BeginFigure(new Point(0, Bounds.Height), true);

            foreach (var point in points)
                geometry.LineTo(point);

            geometry.LineTo(new Point(width, Bounds.Height));
            geometry.EndFigure(true);
        }

        if (Area is { } fill)
            context.DrawGeometry(fill, null, area);

        if (Stroke is { } stroke)
            context.DrawGeometry(null, new Pen(stroke, 1.5) { LineJoin = PenLineJoin.Round }, line);
    }
}
