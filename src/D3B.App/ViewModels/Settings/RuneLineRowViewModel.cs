using CommunityToolkit.Mvvm.ComponentModel;
using D3B.Bot.Settings;

namespace D3B.App.ViewModels.Settings;

/// <summary>A line of the item in the smithmagic profile's table: its natural range, its value now when a bot's workshop holds the item, and what the run does of it (D590).</summary>
internal sealed partial class RuneLineRowViewModel : ObservableObject
{
    private readonly Action _changed;
    private bool _quiet;

    /// <summary>Gets the characteristic the line gives.</summary>
    public int Characteristic { get; }

    /// <summary>Gets the characteristic's name.</summary>
    public string Name { get; }

    /// <summary>Gets the natural range, as « 16–20 ».</summary>
    public string Range { get; }

    /// <summary>Gets the line's value in a bot's workshop now, or a dash.</summary>
    public string Current { get; }

    /// <summary>Gets whether a bot's workshop gave the line's value now.</summary>
    public bool HasCurrent { get; }

    /// <summary>Gets the most the floor may be: the line's natural maximum.</summary>
    public decimal Maximum { get; }

    /// <summary>Gets or sets the value the run raises the line to.</summary>
    [ObservableProperty]
    public partial decimal? Floor { get; set; }

    /// <summary>Gets or sets whether the line's Pa rune may be used.</summary>
    [ObservableProperty]
    public partial bool AllowPa { get; set; }

    /// <summary>Gets or sets whether the line's Ra rune may be used.</summary>
    [ObservableProperty]
    public partial bool AllowRa { get; set; }

    /// <summary>Gets the priorities, A to D, the line's chosen.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<SegmentViewModel> Priorities { get; private set; } = [];

    /// <summary>Gets the line's priority.</summary>
    public LinePriority Priority { get; private set; }

    /// <summary>Gets whether the run leaves the line as it is: priority D.</summary>
    public bool IsKept => Priority is LinePriority.D;

    /// <summary>Gets the line as the setting holds it.</summary>
    public RuneLine Line => new() { Characteristic = Characteristic, Floor = (int)(Floor ?? 0), AllowPa = AllowPa, AllowRa = AllowRa, Priority = Priority };

    /// <summary>Initializes a new instance of the <see cref="RuneLineRowViewModel"/> class.</summary>
    /// <param name="line">The line as the setting holds it, or its default.</param>
    /// <param name="name">The characteristic's name.</param>
    /// <param name="minimum">The least the line naturally rolls.</param>
    /// <param name="maximum">The most it naturally rolls.</param>
    /// <param name="current">Its value in a bot's workshop now, if one holds the item.</param>
    /// <param name="changed">Tells the field the line changed.</param>
    public RuneLineRowViewModel(RuneLine line, string name, int minimum, int maximum, int? current, Action changed)
    {
        _changed = changed;
        Characteristic = line.Characteristic;
        Name = name;
        Range = minimum == maximum ? maximum.ToString(System.Globalization.CultureInfo.CurrentCulture) : $"{minimum}–{maximum}";
        Current = current?.ToString(System.Globalization.CultureInfo.CurrentCulture) ?? "–";
        HasCurrent = current is not null;
        Maximum = maximum;
        _quiet = true;
        Floor = line.Floor;
        AllowPa = line.AllowPa;
        AllowRa = line.AllowRa;
        Choose(line.Priority);
        _quiet = false;
    }

    private void Choose(LinePriority priority)
    {
        Priority = priority;
        Priorities = [.. Enum.GetValues<LinePriority>().Select(value => new SegmentViewModel(new OptionViewModel(value, value.ToString()), value == priority, chosen => Choose((LinePriority)chosen.Value)))];
        OnPropertyChanged(nameof(IsKept));

        if (!_quiet)
            _changed();
    }

    partial void OnFloorChanged(decimal? value)
    {
        if (!_quiet && value is not null)
            _changed();
    }

    partial void OnAllowPaChanged(bool value)
    {
        if (!_quiet)
            _changed();
    }

    partial void OnAllowRaChanged(bool value)
    {
        if (!_quiet)
            _changed();
    }
}
