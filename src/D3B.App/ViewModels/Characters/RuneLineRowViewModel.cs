using System.Globalization;
using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using D3B.App.Localization;
using D3B.Bot.Smithmagic;

namespace D3B.App.ViewModels.Characters;

/// <summary>A line of the item in its smithmagic setup: its picture, natural range, value now, target and whether the run ignores it, its slider's marks and the runes at hand for it (D617, D620).</summary>
internal sealed partial class RuneLineRowViewModel : ObservableObject
{
    private readonly Action _changed;
    private readonly Func<int, int?> _thresholdOf;
    private readonly Localizer _localizer;
    private bool _quiet;
    private bool _exo;

    /// <summary>Gets the characteristic the line gives.</summary>
    public int Characteristic { get; }

    /// <summary>Gets the characteristic's name.</summary>
    public string Name { get; }

    /// <summary>Gets the characteristic's picture, if the pack holds it.</summary>
    public IImage? Icon { get; }

    /// <summary>Gets whether the line has a picture.</summary>
    public bool HasIcon => Icon is not null;

    /// <summary>Gets the natural range, as « 16–20 ».</summary>
    public string Range { get; }

    /// <summary>Gets the least the line rolls, where its slider starts.</summary>
    public double NaturalMinimum { get; }

    /// <summary>Gets the line's natural maximum, which a target past is an overmage (D653).</summary>
    public decimal Maximum { get; }

    /// <summary>Gets the most the target may be, as its setup allows it: the natural maximum, or the overmage the game lets the line reach (D653).</summary>
    public int Most { get; private set; } = int.MaxValue;

    /// <summary>Gets the line's natural maximum, where its slider ends.</summary>
    public double NaturalMaximum => (double)Maximum;

    /// <summary>Gets whether the line rolls more than one value, so that its slider moves.</summary>
    public bool HasRange => NaturalMaximum > NaturalMinimum;

    /// <summary>Gets the line's value in the workshop now, said.</summary>
    [ObservableProperty]
    public partial string Current { get; set; } = "";

    /// <summary>Gets the line's value in the workshop now, which the slider marks.</summary>
    [ObservableProperty]
    public partial double? CurrentValue { get; private set; }

    /// <summary>Gets whether the line went past its natural maximum, an overmage.</summary>
    [ObservableProperty]
    public partial bool IsOvermaged { get; private set; }

    /// <summary>Gets how far the line is toward its natural maximum, from 0 to 100.</summary>
    [ObservableProperty]
    public partial double Fill { get; private set; }

    /// <summary>Gets where its floor is toward its natural maximum, from 0 to 100, unless it is ignored.</summary>
    [ObservableProperty]
    public partial double? Mark { get; private set; }

    /// <summary>Gets whether the line reached its floor, or is ignored.</summary>
    [ObservableProperty]
    public partial bool IsReached { get; private set; } = true;

    /// <summary>Gets the value under which DofusFM still raises the line before its final pass, its overmage threshold, which the slider marks.</summary>
    [ObservableProperty]
    public partial double? Threshold { get; private set; }

    /// <summary>Gets the slider's tooltip: the line's marks, said.</summary>
    [ObservableProperty]
    public partial string SliderTip { get; private set; } = "";

    /// <summary>Gets the runes at hand for the line, its normal, Pa and Ra runes.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<RuneStockViewModel> Stock { get; private set; } = [];

    /// <summary>Gets whether the line still wants raising and no rune of it is at hand.</summary>
    [ObservableProperty]
    public partial bool LacksRunes { get; private set; }

    /// <summary>Gets whether the target is past the natural maximum, an overmage the run tries for as an exo (D653).</summary>
    [ObservableProperty]
    public partial bool IsOvermageTarget { get; private set; }

    /// <summary>Gets why the target typed was refused and lowered, empty when it was not.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsRefused))]
    public partial string Refusal { get; private set; } = "";

    /// <summary>Gets whether the target typed was refused.</summary>
    public bool IsRefused => Refusal.Length > 0;

    /// <summary>Gets or sets the value the run raises the line to.</summary>
    [ObservableProperty]
    public partial decimal? Floor { get; set; }

    /// <summary>Gets or sets whether the run leaves the line as it is.</summary>
    [ObservableProperty]
    public partial bool Ignored { get; set; }

    /// <summary>Gets the line as the setup holds it.</summary>
    public RuneLine Line => new() { Characteristic = Characteristic, Floor = (int)(Floor ?? 0), Ignored = Ignored };

    private int Value { get; set; }

    /// <summary>Initializes a new instance of the <see cref="RuneLineRowViewModel"/> class.</summary>
    /// <param name="line">The line as the setup holds it, or its default.</param>
    /// <param name="name">The characteristic's name.</param>
    /// <param name="icon">The characteristic's picture, if the pack holds it.</param>
    /// <param name="range">The line's natural range.</param>
    /// <param name="thresholdOf">Gives DofusFM's overmage threshold of the line for a floor, if its runes say one.</param>
    /// <param name="changed">Tells the setup the line changed.</param>
    /// <param name="localizer">The app's texts.</param>
    public RuneLineRowViewModel(RuneLine line, string name, IImage? icon, NaturalRange range, Func<int, int?> thresholdOf, Action changed, Localizer localizer)
    {
        ArgumentNullException.ThrowIfNull(line);

        var maximum = range.Maximum == 0 ? range.Minimum : range.Maximum;
        var culture = CultureInfo.CurrentCulture;

        _changed = changed;
        _thresholdOf = thresholdOf;
        _localizer = localizer;
        Characteristic = line.Characteristic;
        Name = name;
        Icon = icon;
        Range = range.Minimum == maximum ? maximum.ToString(culture) : $"{range.Minimum.ToString(culture)}–{maximum.ToString(culture)}";
        NaturalMinimum = range.Minimum;
        Maximum = maximum;
        _quiet = true;
        Floor = line.Floor;
        Ignored = line.Ignored;
        _quiet = false;
    }

    /// <summary>Shows the line's value in the workshop now, against its floor.</summary>
    /// <param name="value">The value.</param>
    /// <param name="culture">How numbers are written.</param>
    public void Show(int value, CultureInfo culture)
    {
        Value = value;
        Current = value.ToString(culture);
        CurrentValue = value;
        IsOvermaged = value > NaturalMaximum;
        Gauge();
    }

    /// <summary>Shows the runes at hand for the line.</summary>
    /// <param name="stock">Its normal, Pa and Ra runes, those the catalog has.</param>
    public void ShowStock(IReadOnlyList<RuneStockViewModel> stock)
    {
        ArgumentNullException.ThrowIfNull(stock);

        // Read every 250 ms: a list made again would draw its chips again each time.
        if (!stock.SequenceEqual(Stock))
            Stock = stock;

        LacksRunes = !IsReached && stock.All(rune => rune.Count == 0);
    }

    /// <summary>Sets the floor without telling the setup, which tells itself once.</summary>
    /// <param name="floor">The floor.</param>
    /// <param name="ignored">Whether the run ignores the line.</param>
    public void Set(int floor, bool ignored)
    {
        _quiet = true;
        Floor = floor;
        Ignored = ignored;
        _quiet = false;
        Refusal = "";
    }

    /// <summary>Sets the most the target may be, the setup's other lines as they are; a target past it is lowered to it, and says why (D653).</summary>
    /// <param name="most">The most.</param>
    /// <param name="exo">Whether the setup is an exo run, which keeps every line within its maximum.</param>
    /// <returns>Whether the target was lowered.</returns>
    public bool Limit(int most, bool exo)
    {
        Most = most;
        _exo = exo;

        if (Floor is not { } floor || floor <= most)
            return false;

        Set(most, Ignored);
        Refusal = RefusalOf((int)floor);

        return true;
    }

    /// <summary>Gets the floor a preset gives the line.</summary>
    /// <param name="preset">The preset.</param>
    /// <returns>The floor.</returns>
    public int FloorOf(LinePreset preset)
    {
        var minimum = (int)NaturalMinimum;
        var maximum = (int)Maximum;

        return preset switch
        {
            LinePreset.Max => maximum,
            LinePreset.Mid => minimum + ((maximum - minimum) / 2),
            LinePreset.Min => minimum,
            _ => Math.Clamp(Value, 0, maximum),
        };
    }

    // Why a target past the most was refused: an exo run's lines stay within their maximum, else the game's 101 of weight.
    private string RefusalOf(int asked)
    {
        var key = _exo ? "RuneLinesRefusedExo" : Most > Maximum ? "RuneLinesRefusedOvermage" : "RuneLinesRefusedNoOvermage";

        return _localizer.Format(key, asked, Most);
    }

    private void Gauge()
    {
        var maximum = (double)Math.Max(Maximum, 1);

        Fill = Math.Clamp(100.0 * Value / maximum, 0, 100);
        Mark = Ignored || Floor is not { } floor ? null : Math.Clamp(100.0 * (double)floor / maximum, 0, 100);
        IsReached = Ignored || Value >= (int)(Floor ?? 0);
        IsOvermageTarget = !Ignored && Floor > Maximum;
        Threshold = Ignored || Floor is not { } target ? null : _thresholdOf((int)target) is { } threshold && threshold > NaturalMinimum && threshold < (double)target ? threshold : null;
        LacksRunes = !IsReached && Stock.Count > 0 && Stock.All(rune => rune.Count == 0);
        SliderTip = Threshold is { } shown
            ? _localizer.Format("RuneSliderTipThreshold", Value, (int)(Floor ?? 0), (int)shown)
            : _localizer.Format("RuneSliderTip", Value, (int)(Floor ?? 0));
    }

    partial void OnFloorChanged(decimal? value)
    {
        // A target typed past what the game allows is lowered to it, the line saying why.
        if (!_quiet && value is { } asked && asked > Most)
        {
            Floor = Most;
            Refusal = RefusalOf((int)asked);

            return;
        }

        if (!_quiet)
            Refusal = "";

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
