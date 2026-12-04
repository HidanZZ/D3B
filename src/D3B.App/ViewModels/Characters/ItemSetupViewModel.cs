using System.Collections.Immutable;
using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using D3B.App.Localization;
using D3B.App.ViewModels.Settings;
using D3B.Bot.Runtime;
using D3B.Bot.Smithmagic;

namespace D3B.App.ViewModels.Characters;

/// <summary>The smithmagic setup of the item a character's workshop holds, as its workspace edits it: a row a line, the run, its exo, the line whose drop stops it, its budgets, its pace, its restock and its prices' refresh (D603, D606, D607, D608).</summary>
/// <remarks>
/// An item with no setup saved shows the earlier tool's defaults, and the run spends no rune until it is saved. A setup saved
/// is read by the run before each rune: a change applies from the next one, never to the one in flight. The pace of a setup
/// saved, and its custom pause, are saved as soon as chosen, so that a run speeds up or slows down without the rest of the
/// edits being saved; each preset says the pause it waits at the bot's pause now (D624).
/// </remarks>
internal sealed partial class ItemSetupViewModel : ObservableObject
{
    private readonly SmithmagicSetups _setups;
    private readonly IReadOnlyList<NaturalRange> _ranges;
    private readonly Localizer _localizer;
    private readonly IReadOnlyList<RuneDefinition> _catalog;
    private ImmutableSortedDictionary<int, long> _caps = ImmutableSortedDictionary<int, long>.Empty;
    private ImmutableSortedDictionary<int, int> _lots = ImmutableSortedDictionary<int, int>.Empty;
    private bool _reading;
    private BotDelays _delays = BotDelays.Measured;

    /// <summary>Gets the least custom pause, in milliseconds, which a pause under it is raised to.</summary>
    public static decimal LeastPause { get; } = (decimal)SmithmagicActivity.LeastAfterRune.TotalMilliseconds;

    /// <summary>Gets the most custom pause, in milliseconds, which a pause over it is lowered to.</summary>
    public static decimal MostPause { get; } = (decimal)SmithmagicActivity.MostAfterRune.TotalMilliseconds;

    /// <summary>Gets the item, by its identifier in the client's table.</summary>
    public int ItemId { get; }

    /// <summary>Gets the item's name.</summary>
    public string ItemName { get; }

    /// <summary>Gets the item's lines.</summary>
    public IReadOnlyList<RuneLineRowViewModel> Rows { get; }

    /// <summary>Gets the runs, as segments, the one chosen marked.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<SegmentViewModel> Runs { get; private set; } = [];

    /// <summary>Gets what crafting the item costs at the marketplace's prices and, with the runes the run spent, what it costs in all, or nothing when it has no recipe (D611).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasCraftCost))]
    public partial string CraftCost { get; set; } = "";

    /// <summary>Gets what the craft's cost leaves out or how it is reckoned, for its tooltip.</summary>
    [ObservableProperty]
    public partial string CraftCostTip { get; set; } = "";

    /// <summary>Gets whether the item's craft cost is said.</summary>
    public bool HasCraftCost => CraftCost.Length > 0;

    /// <summary>Gets what the exo aimed at earns against the marketplace, said, or an empty text for a standard run (D618).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasExoProfit))]
    public partial string ExoProfit { get; set; } = "";

    /// <summary>Gets what its figures are made of, said.</summary>
    [ObservableProperty]
    public partial string ExoProfitTip { get; set; } = "";

    /// <summary>Gets or sets whether the exo makes kamas.</summary>
    [ObservableProperty]
    public partial bool IsExoProfitable { get; set; }

    /// <summary>Gets or sets whether the exo loses kamas.</summary>
    [ObservableProperty]
    public partial bool IsExoLoss { get; set; }

    /// <summary>Gets whether what the exo earns is said.</summary>
    public bool HasExoProfit => ExoProfit.Length > 0;

    /// <summary>Gets or sets the chance an exo rune takes on the item, in percent, or <see langword="null"/> for the app's (D618).</summary>
    [ObservableProperty]
    public partial decimal? ExoChance { get; set; }

    /// <summary>Gets or sets the least roll of a base, in percent, or <see langword="null"/> for the app's (D618).</summary>
    [ObservableProperty]
    public partial decimal? ExoMinimumRoll { get; set; }

    /// <summary>Gets or sets the app's chance, said, which an empty chance stands for.</summary>
    [ObservableProperty]
    public partial string ExoChanceDefault { get; set; } = "";

    /// <summary>Gets or sets the app's least roll, said, which an empty roll stands for.</summary>
    [ObservableProperty]
    public partial string ExoMinimumRollDefault { get; set; } = "";

    /// <summary>Gets the paces, as segments, the one chosen marked.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<SegmentViewModel> Paces { get; private set; } = [];

    /// <summary>Gets the exos offered.</summary>
    public IReadOnlyList<OptionViewModel> Exos { get; }

    /// <summary>Gets or sets the exo chosen.</summary>
    [ObservableProperty]
    public partial OptionViewModel? Exo { get; set; }

    /// <summary>Gets the lines whose drop may stop a standard run.</summary>
    public IReadOnlyList<OptionViewModel> Drops { get; }

    /// <summary>Gets or sets the line whose drop stops a standard run.</summary>
    [ObservableProperty]
    public partial OptionViewModel? Drop { get; set; }

    /// <summary>Gets or sets the most runes a run passes, empty for no limit.</summary>
    [ObservableProperty]
    public partial decimal? MaxRunes { get; set; }

    /// <summary>Gets or sets the most kamas a run's runes may cost, empty for no limit.</summary>
    [ObservableProperty]
    public partial decimal? MaxKamas { get; set; }

    /// <summary>Gets or sets whether the run buys the runes it lacks on the runes' marketplace.</summary>
    [ObservableProperty]
    public partial bool Restock { get; set; }

    /// <summary>Gets how a restock caps a rune's price, as segments, the one chosen marked.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<SegmentViewModel> RestockPrices { get; private set; } = [];

    /// <summary>Gets how a restock caps a rune's price.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsRestockAuto))]
    public partial RestockPrice RestockPrice { get; private set; }

    /// <summary>Gets or sets the margin over a rune's known price an automatic cap allows, in percent.</summary>
    [ObservableProperty]
    public partial decimal? RestockMargin { get; set; }

    /// <summary>Gets or sets the most kamas a run's purchases may cost.</summary>
    [ObservableProperty]
    public partial decimal? RestockSpendLimit { get; set; }

    /// <summary>Gets the setup's runes, each its cap, which a fixed price reads.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<RestockCapViewModel> RestockCaps { get; private set; } = [];

    /// <summary>Gets or sets whether a run reads its runes' prices at the runes' marketplace before starting, when one is missing or too old (D608).</summary>
    [ObservableProperty]
    public partial bool RefreshPrices { get; set; }

    /// <summary>Gets or sets how old a price may be, in hours, before a run reads it again.</summary>
    [ObservableProperty]
    public partial decimal? PricesMaxHours { get; set; }

    /// <summary>Gets whether a restock caps a rune's price at its known price and a margin.</summary>
    public bool IsRestockAuto => RestockPrice is RestockPrice.Auto;

    /// <summary>Gets whether the run is an exo.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsStandard))]
    public partial bool IsExo { get; private set; }

    /// <summary>Gets the pace chosen.</summary>
    [ObservableProperty]
    public partial SmithmagicPace Pace { get; private set; } = SmithmagicPace.X3;

    /// <summary>Gets or sets the custom pace's pause after a rune, in milliseconds, empty for D3B's default pause; a pause typed chooses the custom pace (D624).</summary>
    [ObservableProperty]
    public partial decimal? CustomPause { get; set; }

    /// <summary>Gets whether the setup is saved.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Badge), nameof(HasUnsavedChanges))]
    [NotifyCanExecuteChangedFor(nameof(RevertCommand))]
    public partial bool IsSaved { get; private set; }

    /// <summary>Gets whether the setup shown differs from the one saved, or none is.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasUnsavedChanges))]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand), nameof(RevertCommand))]
    public partial bool IsDirty { get; private set; }

    /// <summary>Gets how many lines reached their target, said: « 7/10 at target ».</summary>
    [ObservableProperty]
    public partial string Reached { get; private set; } = "";

    /// <summary>Gets whether every line reached its target.</summary>
    [ObservableProperty]
    public partial bool IsAllReached { get; private set; }

    /// <summary>Gets the item's icon, if the pack holds it.</summary>
    public IImage? Icon { get; init; }

    /// <summary>Gets the item's level, said.</summary>
    public string Level { get; init; } = "";

    /// <summary>Gets the item's type, by its identifier in the client's table, which a setup may be copied within.</summary>
    public int TypeId { get; init; }

    /// <summary>Gets the badge saying whether the setup is saved.</summary>
    public string Badge => IsSaved ? _localizer["BadgeSaved"] : _localizer["BadgeNotSaved"];

    /// <summary>Gets whether the run is a standard one.</summary>
    public bool IsStandard => !IsExo;

    /// <summary>Gets whether a saved setup was changed and not saved again: the run still reads the one saved.</summary>
    public bool HasUnsavedChanges => IsSaved && IsDirty;

    /// <summary>Initializes a new instance of the <see cref="ItemSetupViewModel"/> class.</summary>
    /// <param name="item">The item in the workshop.</param>
    /// <param name="itemName">Its name.</param>
    /// <param name="ranges">Its natural lines.</param>
    /// <param name="catalog">The ordinary runes.</param>
    /// <param name="setups">The items' saved setups.</param>
    /// <param name="rowOf">Makes a line's row from the line, its range and what tells the setup it changed.</param>
    /// <param name="localizer">The app's texts.</param>
    public ItemSetupViewModel(int item, string itemName, IReadOnlyList<NaturalRange> ranges, IReadOnlyList<RuneDefinition> catalog, SmithmagicSetups setups, Func<RuneLine, NaturalRange, Action, RuneLineRowViewModel> rowOf, Localizer localizer)
    {
        _setups = setups;
        _ranges = ranges;
        _localizer = localizer;
        _catalog = catalog;
        ItemId = item;
        ItemName = itemName;

        var saved = setups.Find(item);
        var setup = (saved ?? new SmithmagicSetup { ItemId = item }).Reconcile(ranges, catalog);

        _reading = true;
        Rows = [.. setup.Lines.Select(line => rowOf(line, ranges.First(range => range.CharacteristicId == line.Characteristic), Changed))];
        Exos = [.. Enum.GetValues<ExoTarget>().Select(exo => new OptionViewModel(exo, localizer["Exo" + exo]))];
        Drops = [.. Enum.GetValues<DropStop>().Select(drop => new OptionViewModel(drop, localizer["Drop" + drop]))];
        Fill(setup);
        IsSaved = saved is not null;
        _reading = false;
        IsDirty = saved is null || !Same(saved, setup);
        Count();
    }

    /// <summary>Gets the setup as shown.</summary>
    public SmithmagicSetup Setup => new()
    {
        ItemId = ItemId,
        Lines = [.. Rows.Select(row => row.Line)],
        Run = IsExo ? SmithmagicRun.Exo : SmithmagicRun.Standard,
        Exo = Exo is { } exo ? (ExoTarget)exo.Value : ExoTarget.ActionPoints,
        StopOnDrop = Drop is { } drop ? (DropStop)drop.Value : DropStop.Never,
        MaxRunes = MaxRunes is { } runes && runes > 0 ? (int)runes : null,
        MaxKamas = MaxKamas is { } kamas && kamas > 0 ? (long)kamas : null,
        ExoChance = ExoChance is { } chance && chance > 0 ? Math.Min(chance, 100) : null,
        ExoMinimumRoll = ExoMinimumRoll is { } roll && roll >= 0 ? (int)Math.Min(roll, 100) : null,
        Pace = Pace,
        CustomPause = CustomPause is { } pause ? (int)Math.Clamp(pause, LeastPause, MostPause) : SmithmagicSetup.DefaultCustomPause,
        Restock = new RestockSetup
        {
            Enabled = Restock,
            Lots = _lots,
            Price = RestockPrice,
            Margin = RestockMargin is { } margin && margin >= 0 ? (int)margin : 0,
            Caps = _caps,
            SpendLimit = RestockSpendLimit is { } limit && limit >= 0 ? (long)limit : 0,
        },
        RefreshPrices = RefreshPrices,
        PricesMaxHours = PricesMaxHours is { } hours && hours >= 1 ? (int)hours : 1,
    };

    // A setup read against the item's lines is the one saved when it kept every line as it was.
    private static bool Same(SmithmagicSetup saved, SmithmagicSetup read)
    {
        return saved.Run == read.Run && saved.Exo == read.Exo && saved.StopOnDrop == read.StopOnDrop && saved.MaxRunes == read.MaxRunes
            && saved.MaxKamas == read.MaxKamas && saved.Pace == read.Pace && saved.CustomPause == read.CustomPause && saved.Restock == read.Restock && saved.RefreshPrices == read.RefreshPrices
            && saved.PricesMaxHours == read.PricesMaxHours && saved.ExoChance == read.ExoChance && saved.ExoMinimumRoll == read.ExoMinimumRoll && saved.Lines.SequenceEqual(read.Lines);
    }

    /// <summary>Shows the item's lines as they are in the workshop now.</summary>
    /// <param name="values">Each line's value, by characteristic.</param>
    public void Show(IReadOnlyDictionary<int, int> values)
    {
        ArgumentNullException.ThrowIfNull(values);

        foreach (var row in Rows)
            row.Show(values.GetValueOrDefault(row.Characteristic), _localizer.Culture);

        Count();
    }

    /// <summary>Says each preset's pause after a rune at the bot's pause between two steps now, made again only when it changed (D624).</summary>
    /// <param name="delays">The bot's delays.</param>
    public void ShowPauses(BotDelays delays)
    {
        ArgumentNullException.ThrowIfNull(delays);

        if (delays.BetweenSteps == _delays.BetweenSteps)
            return;

        _delays = delays;
        Paces = PacesOf(Pace);
    }

    /// <summary>Lists the setup's runes for their lots and caps, made again only when they changed.</summary>
    /// <param name="runes">Each rune, its picture, its name, and its name and price known said.</param>
    public void ShowRunes(IReadOnlyList<(int Rune, IImage? Icon, string Name, string Tip)> runes)
    {
        ArgumentNullException.ThrowIfNull(runes);

        if (runes.Select(rune => rune.Rune).SequenceEqual(RestockCaps.Select(row => row.Rune)))
            return;

        var restock = new RestockSetup { Lots = _lots };

        RestockCaps =
        [
            .. runes.Select(rune => new RestockCapViewModel(rune.Rune, rune.Icon, rune.Name, rune.Tip, _localizer.Format("RestockLotTip", rune.Name), _caps.TryGetValue(rune.Rune, out var cap) ? cap : null, restock.LotOf(rune.Rune), CapChanged, LotChanged)
            {
                IsFixed = RestockPrice is RestockPrice.Fixed,
            }),
        ];
    }

    /// <summary>Shows another setup in place of this one, unsaved: a draft kept, a setup copied from another item, or one imported.</summary>
    /// <param name="setup">The setup, of any item: what it says of each of this item's lines it names, the others left as they are.</param>
    public void Load(SmithmagicSetup setup)
    {
        ArgumentNullException.ThrowIfNull(setup);

        var read = setup.CopyTo(ItemId, _ranges, _catalog);
        var named = setup.Lines.Select(line => line.Characteristic).ToHashSet();

        _reading = true;

        foreach (var row in Rows.Where(row => named.Contains(row.Characteristic)))
        {
            var line = read.Lines.First(line => line.Characteristic == row.Characteristic);

            row.Set(line.Floor, line.Ignored);
        }

        Fill(read);
        _reading = false;
        Changed();
    }

    private void Fill(SmithmagicSetup setup)
    {
        Exo = Exos.First(option => (ExoTarget)option.Value == setup.Exo);
        Drop = Drops.First(option => (DropStop)option.Value == setup.StopOnDrop);
        MaxRunes = setup.MaxRunes;
        MaxKamas = setup.MaxKamas;
        ExoChance = setup.ExoChance;
        ExoMinimumRoll = setup.ExoMinimumRoll;
        Restock = setup.Restock.Enabled;
        _lots = setup.Restock.Lots;
        RestockMargin = setup.Restock.Margin;
        RestockSpendLimit = setup.Restock.SpendLimit;
        _caps = setup.Restock.Caps;
        RefreshPrices = setup.RefreshPrices;
        PricesMaxHours = setup.PricesMaxHours;
        CustomPause = setup.CustomPause;

        var restock = new RestockSetup { Lots = _lots };

        foreach (var row in RestockCaps)
        {
            row.Cap = _caps.TryGetValue(row.Rune, out var cap) ? cap : null;
            row.Show(restock.LotOf(row.Rune));
        }

        ChooseRun(setup.Run);
        ChoosePace(setup.Pace);
        ChooseRestockPrice(setup.Restock.Price);
    }

    private void ChooseRestockPrice(RestockPrice price)
    {
        RestockPrice = price;
        RestockPrices = [.. Enum.GetValues<RestockPrice>().Select(value => new SegmentViewModel(new OptionViewModel(value, _localizer["RestockPrice" + value]), value == price, chosen => ChooseRestockPrice((RestockPrice)chosen.Value)))];

        foreach (var row in RestockCaps)
            row.IsFixed = price is RestockPrice.Fixed;

        Changed();
    }

    private void CapChanged(int rune, decimal? cap)
    {
        _caps = cap is { } kamas && kamas > 0 ? _caps.SetItem(rune, (long)kamas) : _caps.Remove(rune);
        Changed();
    }

    // A rune bought by the default lot is not named, so that a setup saved before lots reads as it is shown.
    private void LotChanged(int rune, int lot)
    {
        _lots = lot == RestockSetup.DefaultLot ? _lots.Remove(rune) : _lots.SetItem(rune, lot);
        Changed();
    }

    private void ChooseRun(SmithmagicRun run)
    {
        IsExo = run is SmithmagicRun.Exo;
        Runs = [.. Enum.GetValues<SmithmagicRun>().Select(value => new SegmentViewModel(new OptionViewModel(value, _localizer["Run" + value]), value == run, chosen => ChooseRun((SmithmagicRun)chosen.Value)))];
        Changed();
    }

    private void ChoosePace(SmithmagicPace pace)
    {
        Pace = pace;
        Paces = PacesOf(pace);

        // The run reads its pace from the setup saved: a pace chosen, or a custom pause typed, is saved alone, the other edits
        // left as they are.
        var custom = Setup.CustomPause;

        if (!_reading && _setups.Find(ItemId) is { } saved && (saved.Pace != pace || saved.CustomPause != custom))
            _setups.Save(saved with { Pace = pace, CustomPause = custom });

        Changed();
    }

    // Each preset says the pause it waits after a rune at the bot's pause now; the custom pace says none, its field beside it.
    private SegmentViewModel[] PacesOf(SmithmagicPace pace)
    {
        return
        [
            .. Enum.GetValues<SmithmagicPace>().Select(value => new SegmentViewModel(
                new OptionViewModel(value, _localizer["Pace" + value], value is SmithmagicPace.Custom ? null : _localizer.Format("PaceMilliseconds", (int)SmithmagicActivity.PauseOf(value, _delays).TotalMilliseconds)),
                value == pace,
                chosen => ChoosePace((SmithmagicPace)chosen.Value))),
        ];
    }

    // Measured against the setup saved rather than flagged: a view swapping its setup writes values back, such as a list's
    // choice cleared then set again, and the setup stays clean when they end as saved.
    private void Changed()
    {
        if (_reading)
            return;

        IsDirty = _setups.Find(ItemId) is not { } saved || !Same(saved, Setup);
        Count();
    }

    private void Count()
    {
        var reached = Rows.Count(row => row.IsReached);

        Reached = _localizer.Format("LinesReached", reached, Rows.Count);
        IsAllReached = reached == Rows.Count;
    }

    partial void OnExoChanged(OptionViewModel? value)
    {
        Changed();
    }

    partial void OnDropChanged(OptionViewModel? value)
    {
        Changed();
    }

    partial void OnMaxRunesChanged(decimal? value)
    {
        Changed();
    }

    partial void OnMaxKamasChanged(decimal? value)
    {
        Changed();
    }

    partial void OnExoChanceChanged(decimal? value)
    {
        Changed();
    }

    partial void OnExoMinimumRollChanged(decimal? value)
    {
        Changed();
    }

    partial void OnRestockChanged(bool value)
    {
        Changed();
    }

    partial void OnRestockMarginChanged(decimal? value)
    {
        Changed();
    }

    partial void OnRefreshPricesChanged(bool value)
    {
        Changed();
    }

    partial void OnPricesMaxHoursChanged(decimal? value)
    {
        Changed();
    }

    partial void OnRestockSpendLimitChanged(decimal? value)
    {
        Changed();
    }

    partial void OnCustomPauseChanged(decimal? value)
    {
        // Brought within its bounds first, as the field shows it; then a pause typed chooses the custom pace.
        if (value is { } pause && Math.Clamp(pause, LeastPause, MostPause) is var bounded && bounded != pause)
        {
            CustomPause = bounded;

            return;
        }

        if (_reading)
            return;

        if (value is null && Pace is not SmithmagicPace.Custom)
            Changed();
        else
            ChoosePace(SmithmagicPace.Custom);
    }

    [RelayCommand]
    private void MaxAll()
    {
        Preset(LinePreset.Max);
    }

    [RelayCommand]
    private void MidAll()
    {
        Preset(LinePreset.Mid);
    }

    [RelayCommand]
    private void KeepAll()
    {
        Preset(LinePreset.Keep);
    }

    [RelayCommand]
    private void MinAll()
    {
        Preset(LinePreset.Min);
    }

    // Every line but those ignored, the setup told once.
    private void Preset(LinePreset preset)
    {
        foreach (var row in Rows.Where(row => !row.Ignored))
            row.Set(row.FloorOf(preset), false);

        Changed();
    }

    private bool CanRevert => IsSaved && IsDirty;

    [RelayCommand(CanExecute = nameof(CanRevert))]
    private void Revert()
    {
        if (_setups.Find(ItemId)?.Reconcile(_ranges, _catalog) is not { } saved)
            return;

        _reading = true;

        foreach (var row in Rows)
        {
            var line = saved.Lines.First(line => line.Characteristic == row.Characteristic);

            row.Set(line.Floor, line.Ignored);
        }

        Fill(saved);
        _reading = false;
        IsDirty = false;
        Count();
    }

    [RelayCommand(CanExecute = nameof(IsDirty))]
    private void Save()
    {
        _setups.Save(Setup);
        IsSaved = true;
        IsDirty = false;
    }
}
