using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Media;

namespace D3B.App.Controls;

/// <summary>A smithmagic line's slider over its natural range: its value now filled and marked, DofusFM's overmage threshold marked, and the target a thumb to drag, click, double-click to the maximum or move with the keys (D618).</summary>
/// <remarks>
/// The target is a whole number, as the setup holds it, set two-way: the field beside it shows the same. A line already past
/// its maximum, an overmage, fills its track whole in the overmage's tint.
/// </remarks>
internal sealed class RuneLineSlider : Control
{
    // The thumb's radius: the track starts and ends that far in, so that the thumb at either end stays whole.
    private const double Radius = 6;
    private const double TrackHeight = 4;

    /// <summary>Defines the <see cref="Minimum"/> property.</summary>
    public static readonly StyledProperty<double> MinimumProperty = AvaloniaProperty.Register<RuneLineSlider, double>(nameof(Minimum));

    /// <summary>Defines the <see cref="Maximum"/> property.</summary>
    public static readonly StyledProperty<double> MaximumProperty = AvaloniaProperty.Register<RuneLineSlider, double>(nameof(Maximum), 1);

    /// <summary>Defines the <see cref="Target"/> property.</summary>
    public static readonly StyledProperty<decimal?> TargetProperty = AvaloniaProperty.Register<RuneLineSlider, decimal?>(nameof(Target), defaultBindingMode: BindingMode.TwoWay);

    /// <summary>Defines the <see cref="Current"/> property.</summary>
    public static readonly StyledProperty<double?> CurrentProperty = AvaloniaProperty.Register<RuneLineSlider, double?>(nameof(Current));

    /// <summary>Defines the <see cref="Threshold"/> property.</summary>
    public static readonly StyledProperty<double?> ThresholdProperty = AvaloniaProperty.Register<RuneLineSlider, double?>(nameof(Threshold));

    /// <summary>Defines the <see cref="IsReached"/> property.</summary>
    public static readonly StyledProperty<bool> IsReachedProperty = AvaloniaProperty.Register<RuneLineSlider, bool>(nameof(IsReached));

    /// <summary>Defines the <see cref="TrackBrush"/> property.</summary>
    public static readonly StyledProperty<IBrush?> TrackBrushProperty = AvaloniaProperty.Register<RuneLineSlider, IBrush?>(nameof(TrackBrush));

    /// <summary>Defines the <see cref="FillBrush"/> property.</summary>
    public static readonly StyledProperty<IBrush?> FillBrushProperty = AvaloniaProperty.Register<RuneLineSlider, IBrush?>(nameof(FillBrush));

    /// <summary>Defines the <see cref="ReachedBrush"/> property.</summary>
    public static readonly StyledProperty<IBrush?> ReachedBrushProperty = AvaloniaProperty.Register<RuneLineSlider, IBrush?>(nameof(ReachedBrush));

    /// <summary>Defines the <see cref="OverBrush"/> property.</summary>
    public static readonly StyledProperty<IBrush?> OverBrushProperty = AvaloniaProperty.Register<RuneLineSlider, IBrush?>(nameof(OverBrush));

    /// <summary>Defines the <see cref="ThumbBrush"/> property.</summary>
    public static readonly StyledProperty<IBrush?> ThumbBrushProperty = AvaloniaProperty.Register<RuneLineSlider, IBrush?>(nameof(ThumbBrush));

    /// <summary>Defines the <see cref="MarkBrush"/> property.</summary>
    public static readonly StyledProperty<IBrush?> MarkBrushProperty = AvaloniaProperty.Register<RuneLineSlider, IBrush?>(nameof(MarkBrush));

    /// <summary>Defines the <see cref="ThresholdBrush"/> property.</summary>
    public static readonly StyledProperty<IBrush?> ThresholdBrushProperty = AvaloniaProperty.Register<RuneLineSlider, IBrush?>(nameof(ThresholdBrush));

    private bool _dragging;

    /// <summary>Gets or sets the least the line rolls, the track's start.</summary>
    public double Minimum
    {
        get => GetValue(MinimumProperty);
        set => SetValue(MinimumProperty, value);
    }

    /// <summary>Gets or sets the most the line rolls, the track's end.</summary>
    public double Maximum
    {
        get => GetValue(MaximumProperty);
        set => SetValue(MaximumProperty, value);
    }

    /// <summary>Gets or sets the target, which the thumb sets.</summary>
    public decimal? Target
    {
        get => GetValue(TargetProperty);
        set => SetValue(TargetProperty, value);
    }

    /// <summary>Gets or sets the line's value now, filled and marked, if known.</summary>
    public double? Current
    {
        get => GetValue(CurrentProperty);
        set => SetValue(CurrentProperty, value);
    }

    /// <summary>Gets or sets DofusFM's overmage threshold, marked under the track, if the line has one.</summary>
    public double? Threshold
    {
        get => GetValue(ThresholdProperty);
        set => SetValue(ThresholdProperty, value);
    }

    /// <summary>Gets or sets whether the line reached its target, its fill then in the reached tint.</summary>
    public bool IsReached
    {
        get => GetValue(IsReachedProperty);
        set => SetValue(IsReachedProperty, value);
    }

    /// <summary>Gets or sets the track's brush.</summary>
    public IBrush? TrackBrush
    {
        get => GetValue(TrackBrushProperty);
        set => SetValue(TrackBrushProperty, value);
    }

    /// <summary>Gets or sets the fill's brush below the target.</summary>
    public IBrush? FillBrush
    {
        get => GetValue(FillBrushProperty);
        set => SetValue(FillBrushProperty, value);
    }

    /// <summary>Gets or sets the fill's brush once the target is reached.</summary>
    public IBrush? ReachedBrush
    {
        get => GetValue(ReachedBrushProperty);
        set => SetValue(ReachedBrushProperty, value);
    }

    /// <summary>Gets or sets the fill's brush past the natural maximum, an overmage.</summary>
    public IBrush? OverBrush
    {
        get => GetValue(OverBrushProperty);
        set => SetValue(OverBrushProperty, value);
    }

    /// <summary>Gets or sets the thumb's brush.</summary>
    public IBrush? ThumbBrush
    {
        get => GetValue(ThumbBrushProperty);
        set => SetValue(ThumbBrushProperty, value);
    }

    /// <summary>Gets or sets the brush of the value's mark and the thumb's edge.</summary>
    public IBrush? MarkBrush
    {
        get => GetValue(MarkBrushProperty);
        set => SetValue(MarkBrushProperty, value);
    }

    /// <summary>Gets or sets the threshold's brush.</summary>
    public IBrush? ThresholdBrush
    {
        get => GetValue(ThresholdBrushProperty);
        set => SetValue(ThresholdBrushProperty, value);
    }

    static RuneLineSlider()
    {
        AffectsRender<RuneLineSlider>(MinimumProperty, MaximumProperty, TargetProperty, CurrentProperty, ThresholdProperty, IsReachedProperty, TrackBrushProperty, FillBrushProperty, ReachedBrushProperty, OverBrushProperty, ThumbBrushProperty, MarkBrushProperty, ThresholdBrushProperty, IsFocusedProperty);
        FocusableProperty.OverrideDefaultValue<RuneLineSlider>(true);
        HeightProperty.OverrideDefaultValue<RuneLineSlider>(22);
        CursorProperty.OverrideDefaultValue<RuneLineSlider>(new Cursor(StandardCursorType.Hand));
    }

    /// <inheritdoc/>
    public override void Render(DrawingContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        var middle = Bounds.Height / 2;
        var start = Radius;
        var width = Math.Max(Bounds.Width - (2 * Radius), 1);
        var track = new Rect(start, middle - (TrackHeight / 2), width, TrackHeight);

        if (TrackBrush is { } trackBrush)
            context.DrawRectangle(trackBrush, null, new RoundedRect(track, TrackHeight / 2));

        if (Current is { } current)
        {
            var over = current > Maximum;
            var brush = over ? OverBrush : IsReached ? ReachedBrush : FillBrush;
            var x = XOf(current);

            if (brush is not null && x > start)
                context.DrawRectangle(brush, null, new RoundedRect(new Rect(start, track.Y, x - start, TrackHeight), TrackHeight / 2));

            // The value now, a short bar across the track: what the thumb is dragged against.
            if (MarkBrush is { } mark)
                context.DrawRectangle(mark, null, new RoundedRect(new Rect(x - 1, middle - 6, 2, 12), 1));
        }

        if (Threshold is { } threshold && ThresholdBrush is { } thresholdBrush)
        {
            var x = XOf(threshold);
            var below = middle + (TrackHeight / 2) + 2;
            var triangle = new StreamGeometry();

            using (var geometry = triangle.Open())
            {
                geometry.BeginFigure(new Point(x, below), true);
                geometry.LineTo(new Point(x + 4, below + 5));
                geometry.LineTo(new Point(x - 4, below + 5));
                geometry.EndFigure(true);
            }

            context.DrawGeometry(thresholdBrush, null, triangle);
        }

        if (Target is { } target && Maximum > Minimum)
        {
            var center = new Point(XOf((double)target), middle);

            if (IsFocused && ThumbBrush is { } focus)
                context.DrawEllipse(null, new Pen(focus, 2) { LineCap = PenLineCap.Round }, center, Radius + 2.5, Radius + 2.5);

            context.DrawEllipse(ThumbBrush, MarkBrush is { } edge ? new Pen(edge, 1.5) : null, center, Radius, Radius);
        }
    }

    /// <inheritdoc/>
    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnPointerPressed(e);

        if (!IsEffectivelyEnabled || Maximum <= Minimum || !e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
            return;

        // A double-click raises the target to the line's maximum, the most a player asks of a line.
        if (e.ClickCount == 2)
        {
            Target = (decimal)Maximum;
            e.Handled = true;

            return;
        }

        _dragging = true;
        e.Pointer.Capture(this);
        Focus();
        Move(e.GetPosition(this).X);
        e.Handled = true;
    }

    /// <inheritdoc/>
    protected override void OnPointerMoved(PointerEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnPointerMoved(e);

        if (_dragging)
            Move(e.GetPosition(this).X);
    }

    /// <inheritdoc/>
    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnPointerReleased(e);

        if (!_dragging)
            return;

        _dragging = false;
        e.Pointer.Capture(null);
    }

    /// <inheritdoc/>
    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
    {
        base.OnPointerCaptureLost(e);
        _dragging = false;
    }

    /// <inheritdoc/>
    protected override void OnKeyDown(KeyEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnKeyDown(e);

        if (!IsEffectivelyEnabled || Maximum <= Minimum)
            return;

        var now = (double)(Target ?? (decimal)Minimum);
        var page = Math.Max(1, Math.Round((Maximum - Minimum) / 10));
        double? next = e.Key switch
        {
            Key.Left or Key.Down => now - 1,
            Key.Right or Key.Up => now + 1,
            Key.PageDown => now - page,
            Key.PageUp => now + page,
            Key.Home => Minimum,
            Key.End => Maximum,
            _ => null,
        };

        // A target past the maximum, an overmage typed in its field, is never lowered by a key that raises it (D651).
        if (next is { } value)
        {
            Target = (decimal)Math.Clamp(value, Minimum, Math.Max(Maximum, now));
            e.Handled = true;
        }
    }

    private double XOf(double value)
    {
        var span = Maximum - Minimum;
        var share = span <= 0 ? 1 : Math.Clamp((value - Minimum) / span, 0, 1);

        return Radius + (share * Math.Max(Bounds.Width - (2 * Radius), 1));
    }

    private void Move(double x)
    {
        var share = Math.Clamp((x - Radius) / Math.Max(Bounds.Width - (2 * Radius), 1), 0, 1);

        Target = (decimal)Math.Round(Minimum + (share * (Maximum - Minimum)));
    }
}
