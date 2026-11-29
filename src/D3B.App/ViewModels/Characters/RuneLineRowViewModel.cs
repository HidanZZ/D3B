using CommunityToolkit.Mvvm.ComponentModel;
using D3B.Bot.Smithmagic;

namespace D3B.App.ViewModels.Characters;

/// <summary>A line of the item in its smithmagic setup: its natural range, its value now, its floor and whether the run ignores it (D590).</summary>
internal sealed partial class RuneLineRowViewModel : ObservableObject
{
    private readonly Action _changed;
    private readonly bool _quiet;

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

    partial void OnFloorChanged(decimal? value)
    {
        if (!_quiet && value is not null)
            _changed();
    }

    partial void OnIgnoredChanged(bool value)
    {
        if (!_quiet)
            _changed();
    }
}
