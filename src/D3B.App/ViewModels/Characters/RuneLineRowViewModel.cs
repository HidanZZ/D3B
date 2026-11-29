using CommunityToolkit.Mvvm.ComponentModel;
using D3B.Bot.Smithmagic;

namespace D3B.App.ViewModels.Characters;

/// <summary>A line of the item in its smithmagic setup: its natural range, its value now, its floor and whether the run ignores it (D590).</summary>
internal sealed partial class RuneLineRowViewModel : ObservableObject
{
    private readonly Action _changed;
    private readonly bool _quiet;
    private int _value;

    /// <summary>Gets the characteristic the line gives.</summary>
    public int Characteristic { get; }

    /// <summary>Gets the characteristic's name.</summary>
    public string Name { get; }

    /// <summary>Gets the natural range, as « 16–20 ».</summary>
    public string Range { get; }

    /// <summary>Gets the most the floor may be: the line's natural maximum.</summary>
    public decimal Maximum { get; }

    /// <summary>Gets the line's value in the workshop now.</summary>
    [ObservableProperty]
    public partial string Current { get; set; } = "";

    /// <summary>Gets how far the line is toward its natural maximum, from 0 to 100.</summary>
    [ObservableProperty]
    public partial double Fill { get; private set; }

    /// <summary>Gets where its floor is toward its natural maximum, from 0 to 100, unless it is ignored.</summary>
    [ObservableProperty]
    public partial double? Mark { get; private set; }

    /// <summary>Gets whether the line reached its floor, or is ignored.</summary>
    [ObservableProperty]
    public partial bool IsReached { get; private set; } = true;

    /// <summary>Gets or sets the value the run raises the line to.</summary>
    [ObservableProperty]
    public partial decimal? Floor { get; set; }

    /// <summary>Gets or sets whether the run leaves the line as it is.</summary>
    [ObservableProperty]
    public partial bool Ignored { get; set; }

    /// <summary>Gets the line as the setup holds it.</summary>
    public RuneLine Line => new() { Characteristic = Characteristic, Floor = (int)(Floor ?? 0), Ignored = Ignored };

    /// <summary>Initializes a new instance of the <see cref="RuneLineRowViewModel"/> class.</summary>
    /// <param name="line">The line as the setup holds it, or its default.</param>
    /// <param name="name">The characteristic's name.</param>
    /// <param name="range">The line's natural range.</param>
    /// <param name="changed">Tells the setup the line changed.</param>
    public RuneLineRowViewModel(RuneLine line, string name, NaturalRange range, Action changed)
    {
        var maximum = range.Maximum == 0 ? range.Minimum : range.Maximum;
        var culture = System.Globalization.CultureInfo.CurrentCulture;

        _changed = changed;
        Characteristic = line.Characteristic;
        Name = name;
        Range = range.Minimum == maximum ? maximum.ToString(culture) : $"{range.Minimum.ToString(culture)}–{maximum.ToString(culture)}";
        Maximum = maximum;
        _quiet = true;
        Floor = line.Floor;
        Ignored = line.Ignored;
        _quiet = false;
    }

    /// <summary>Shows the line's value in the workshop now, against its floor.</summary>
    /// <param name="value">The value.</param>
    /// <param name="culture">How numbers are written.</param>
    public void Show(int value, System.Globalization.CultureInfo culture)
    {
        _value = value;
        Current = value.ToString(culture);
        Gauge();
    }

    private void Gauge()
    {
        var maximum = (double)Math.Max(Maximum, 1);

        Fill = Math.Clamp(100.0 * _value / maximum, 0, 100);
        Mark = Ignored || Floor is not { } floor ? null : Math.Clamp(100.0 * (double)floor / maximum, 0, 100);
        IsReached = Ignored || _value >= (int)(Floor ?? 0);
    }

    partial void OnFloorChanged(decimal? value)
    {
        Gauge();

        if (!_quiet && value is not null)
            _changed();
    }

    partial void OnIgnoredChanged(bool value)
    {
        Gauge();

        if (!_quiet)
            _changed();
    }
}
