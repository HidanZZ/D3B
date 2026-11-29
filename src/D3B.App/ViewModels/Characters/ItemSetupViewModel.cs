using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using D3B.App.Localization;
using D3B.App.ViewModels.Settings;
using D3B.Bot.Smithmagic;

namespace D3B.App.ViewModels.Characters;

/// <summary>The smithmagic setup of the item a character's workshop holds, as its tab edits it: a row a line, the run, its exo and the line whose drop stops it (D590).</summary>
/// <remarks>
/// An item with no setup saved shows the earlier tool's defaults, and the run spends no rune until it is saved. A setup saved
/// is read by the run before each rune: a change applies from the next one, never to the one in flight.
/// </remarks>
internal sealed partial class ItemSetupViewModel : ObservableObject
{
    private readonly SmithmagicSetups _setups;
    private readonly IReadOnlyList<NaturalRange> _ranges;
    private readonly Localizer _localizer;
    private readonly IReadOnlyList<RuneDefinition> _catalog;
    private bool _reading;

    /// <summary>Gets the item, by its identifier in the client's table.</summary>
    public int ItemId { get; }

    /// <summary>Gets the item's name.</summary>
    public string ItemName { get; }

    /// <summary>Gets the item's lines.</summary>
    public IReadOnlyList<RuneLineRowViewModel> Rows { get; }

    /// <summary>Gets the runs, as segments, the one chosen marked.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<SegmentViewModel> Runs { get; private set; } = [];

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

    /// <summary>Gets whether the run is an exo.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsStandard))]
    public partial bool IsExo { get; private set; }

    /// <summary>Gets whether the setup is saved.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Badge))]
    [NotifyCanExecuteChangedFor(nameof(RevertCommand))]
    public partial bool IsSaved { get; private set; }

    /// <summary>Gets whether the setup shown differs from the one saved, or none is.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand), nameof(RevertCommand))]
    public partial bool IsDirty { get; private set; }

    /// <summary>Gets the item's icon, if the pack holds it.</summary>
    public Avalonia.Media.IImage? Icon { get; init; }

    /// <summary>Gets the item's level, said.</summary>
    public string Level { get; init; } = "";

    /// <summary>Gets the badge saying whether the setup is saved.</summary>
    public string Badge => IsSaved ? _localizer["BadgeSaved"] : _localizer["BadgeNotSaved"];

    /// <summary>Gets whether the run is a standard one.</summary>
    public bool IsStandard => !IsExo;

    /// <summary>Initializes a new instance of the <see cref="ItemSetupViewModel"/> class.</summary>
    /// <param name="item">The item in the workshop.</param>
    /// <param name="itemName">Its name.</param>
    /// <param name="ranges">Its natural lines.</param>
    /// <param name="catalog">The ordinary runes.</param>
    /// <param name="setups">The items' saved setups.</param>
    /// <param name="nameOf">Names a characteristic.</param>
    /// <param name="localizer">The app's texts.</param>
    public ItemSetupViewModel(int item, string itemName, IReadOnlyList<NaturalRange> ranges, IReadOnlyList<RuneDefinition> catalog, SmithmagicSetups setups, Func<int, string> nameOf, Localizer localizer)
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
        Rows = [.. setup.Lines.Select(line => new RuneLineRowViewModel(line, nameOf(line.Characteristic), ranges.First(range => range.CharacteristicId == line.Characteristic), Changed))];
        Exos = [.. Enum.GetValues<ExoTarget>().Select(exo => new OptionViewModel(exo, localizer["Exo" + exo]))];
        Drops = [.. Enum.GetValues<DropStop>().Select(drop => new OptionViewModel(drop, localizer["Drop" + drop]))];
        Exo = Exos.First(option => (ExoTarget)option.Value == setup.Exo);
        Drop = Drops.First(option => (DropStop)option.Value == setup.StopOnDrop);
        ChooseRun(setup.Run);
        IsSaved = saved is not null;
        IsDirty = saved is null || !Same(saved, setup);
        _reading = false;
    }

    /// <summary>Gets the setup as shown.</summary>
    public SmithmagicSetup Setup => new()
    {
        ItemId = ItemId,
        Lines = [.. Rows.Select(row => row.Line)],
        Run = IsExo ? SmithmagicRun.Exo : SmithmagicRun.Standard,
        Exo = Exo is { } exo ? (ExoTarget)exo.Value : ExoTarget.ActionPoints,
        StopOnDrop = Drop is { } drop ? (DropStop)drop.Value : DropStop.Never,
    };

    // A setup read against the item's lines is the one saved when it kept every line as it was.
    private static bool Same(SmithmagicSetup saved, SmithmagicSetup read)
    {
        return saved.Run == read.Run && saved.Exo == read.Exo && saved.StopOnDrop == read.StopOnDrop && saved.Lines.SequenceEqual(read.Lines);
    }

    /// <summary>Shows the item's lines as they are in the workshop now.</summary>
    /// <param name="values">Each line's value, by characteristic.</param>
    public void Show(IReadOnlyDictionary<int, int> values)
    {
        foreach (var row in Rows)
            row.Show(values.GetValueOrDefault(row.Characteristic), _localizer.Culture);
    }

    private void ChooseRun(SmithmagicRun run)
    {
        IsExo = run is SmithmagicRun.Exo;
        Runs = [.. Enum.GetValues<SmithmagicRun>().Select(value => new SegmentViewModel(new OptionViewModel(value, _localizer["Run" + value]), value == run, chosen => ChooseRun((SmithmagicRun)chosen.Value)))];
        Changed();
    }

    // Measured against the setup saved rather than flagged: a view swapping its setup writes values back, such as a list's
    // choice cleared then set again, and the setup stays clean when they end as saved.
    private void Changed()
    {
        if (!_reading)
            IsDirty = _setups.Find(ItemId) is not { } saved || !Same(saved, Setup);
    }

    partial void OnExoChanged(OptionViewModel? value)
    {
        Changed();
    }

    partial void OnDropChanged(OptionViewModel? value)
    {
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

            row.Floor = line.Floor;
            row.Ignored = line.Ignored;
        }

        Exo = Exos.First(option => (ExoTarget)option.Value == saved.Exo);
        Drop = Drops.First(option => (DropStop)option.Value == saved.StopOnDrop);
        ChooseRun(saved.Run);
        _reading = false;
        IsDirty = false;
    }

    [RelayCommand(CanExecute = nameof(IsDirty))]
    private void Save()
    {
        _setups.Save(Setup);
        IsSaved = true;
        IsDirty = false;
    }
}
