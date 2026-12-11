using System.Globalization;
using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using D3B.App.Controls;
using D3B.App.Localization;
using D3B.App.ViewModels.Crafting;
using D3B.App.ViewModels.Market;
using D3B.Bot.Activities;
using D3B.Bot.Characters;
using D3B.Bot.Crafting;
using D3B.Bot.Localization;
using D3B.Bot.Market;
using D3B.Bot.Runtime;
using D3B.Bot.Smithmagic;
using D3B.Data;
using D3B.Data.Icons;
using D3B.Data.Recipes;
using D3B.Data.Texts;
using D3B.Data.World;
using Microsoft.Extensions.DependencyInjection;

namespace D3B.App.ViewModels.Characters;

/// <summary>The smithmagic workspace of a character's tab, in place of its map while it is in a workshop: the item's setup, the run as it goes, what it costs and buys, its summary once over, and the setups saved (D617, D618, D620, D621, D622).</summary>
/// <remarks>
/// <para>
/// Read with the character's tab every 250 ms. The setup is made again only when another item, or the language, came; one
/// changed and not saved is kept as a draft while the item is out, and comes back with it. The runes at hand for each line
/// are the bags' stacks the workshop may use, as the run reads them.
/// </para>
/// <para>
/// A rune's price is the freshest the marketplace showed a bot (<see cref="IItemPrices"/>), older than the setup allows said
/// stale; the run's kamas are counted at the prices known as each rune's result came. Prices are asked again through the
/// character's open runes' marketplace (<see cref="IMarketRefresh"/>); with none open, by a smithmagic run between two
/// runes, or else by a trip to the nearest one and back (<see cref="IPriceTrips"/>), which the run's panel follows.
/// </para>
/// </remarks>
internal sealed partial class SmithmagicWorkspaceViewModel : ObservableObject
{
    private const int RecentShown = 12;

    // A trip's steps as the player sees them: leaving and the journey there are one.
    private static readonly string[] _priceSteps = ["RestockStepGo", "TripStepRead", "RestockStepBack"];
    private static readonly string[] _restockSteps = ["RestockStepGo", "RestockStepBuy", "TripStepRead", "RestockStepBack"];
    private static readonly string[] _walkSteps = ["WorkshopStepGo", "WorkshopStepPut"];

    private readonly Localizer _localizer;
    private readonly CharacterKey _key;
    private readonly Toasts? _toasts;
    private readonly Dialogs? _dialogs;
    private readonly ExoDefaults _exoDefaults;
    private readonly Dictionary<int, SmithmagicSetup> _drafts = [];
    private SmithmagicSetups? _setups;
    private GameTables? _tables;
    private GameTexts? _texts;
    private GameWorld? _world;
    private GameIcons? _icons;
    private IItemPrices? _prices;
    private IItemListings? _listings;
    private ExoRuns? _exoRuns;
    private SmithmagicItems? _items;
    private SmithmagicItemKey? _itemKey;
    private (SmithmagicItemKey Key, int Version, CultureInfo Culture)? _itemTotalsKey;
    private (ItemListing Listing, ExoListing Read)? _exoRead;
    private IMarketRefresh? _market;
    private IPriceTrips? _trips;
    private BotActor? _bot;
    private Bots? _bots;
    private SmithmagicTables? _smithmagic;
    private PriceBook? _book;
    private RecipeCatalog? _recipes;
    private long _spentKamas;
    private TimeProvider _time = TimeProvider.System;
    private CultureInfo? _setupCulture;
    private IReadOnlyList<SmithmagicSetup> _saved = [];
    private int? _workshopItem;
    private int _savedVersion;
    private (int Version, int? Item, Guid? Setup, int? Type, string Filter, CultureInfo Culture)? _savedKey;
    private int _listedVersion = -1;
    private (int ItemId, int Uid, Guid? SetupId)? _editing;
    private (ActivityRun Run, SmithmagicSession Session, CultureInfo Culture, int Items)? _summaryKey;
    private (int Count, CultureInfo Culture)? _purchasesKey;

    /// <summary>Gets the setup of the item the workshop holds, which the workspace edits, if it holds one.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSetup), nameof(ShowsEmpty), nameof(ShowsAway))]
    public partial ItemSetupViewModel? Setup { get; private set; }

    /// <summary>Gets whether the editor shows an item of the bags the queue asked for, not the workshop's (D643).</summary>
    [ObservableProperty]
    public partial bool IsEditingQueued { get; private set; }

    /// <summary>Gets or sets what the way back to the queue does, which the character's tab sets.</summary>
    public Action? BackToQueue { get; set; }

    /// <summary>Gets the setups saved the filter keeps, the item in the workshop's first.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasNoMatch))]
    public partial IReadOnlyList<SavedSetupViewModel> SavedSetups { get; private set; } = [];

    /// <summary>Gets or sets the filter of the setups saved: a part of the item's name.</summary>
    [ObservableProperty]
    public partial string SetupFilter { get; set; } = "";

    /// <summary>Gets whether a setup is saved.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasNoMatch))]
    public partial bool HasSavedSetups { get; private set; }

    /// <summary>Gets how many setups are saved, said.</summary>
    [ObservableProperty]
    public partial string SavedCount { get; private set; } = "";

    /// <summary>Gets what the run does now, said.</summary>
    [ObservableProperty]
    public partial string Doing { get; private set; } = "";

    /// <summary>Gets the picture of the rune in flight, or of the item the run waits for.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasDoingIcon))]
    public partial IImage? DoingIcon { get; private set; }

    /// <summary>Gets whether a smithmagic run goes on.</summary>
    [ObservableProperty]
    public partial bool IsRunning { get; private set; }

    /// <summary>Gets whether the run passed a rune.</summary>
    [ObservableProperty]
    public partial bool HasRunes { get; private set; }

    /// <summary>Gets how many runes the run passed, said.</summary>
    [ObservableProperty]
    public partial string RuneCount { get; private set; } = "";

    /// <summary>Gets whether the run is an exo run, whose exo runes are counted (D637).</summary>
    [ObservableProperty]
    public partial bool HasExoTries { get; private set; }

    /// <summary>Gets how many exo runes the exo run passed, and the kamas its runes cost when they are known, said (D637).</summary>
    [ObservableProperty]
    public partial string ExoTries { get; private set; } = "";

    /// <summary>Gets whether the object in the workshop, or the run's last, has totals from its runs (D641).</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ResetItemTotalsCommand))]
    public partial bool HasItemTotals { get; private set; }

    /// <summary>Gets the object's totals over its runs, said under its title: its runes, their kamas and its exo tries (D641).</summary>
    [ObservableProperty]
    public partial string ItemTotals { get; private set; } = "";

    /// <summary>Gets when the object was first and last forged, the time spent and its outcomes, said (D641).</summary>
    [ObservableProperty]
    public partial string ItemTotalsTip { get; private set; } = "";

    /// <summary>Gets whether the object's totals can be set back to zero: it has some, and the app asks first.</summary>
    public bool CanResetItemTotals => HasItemTotals && _dialogs is not null;

    /// <summary>Gets the run's pace in runes a minute, said.</summary>
    [ObservableProperty]
    public partial string RunesPerMinute { get; private set; } = "";

    /// <summary>Gets the runes' outcomes and their shares.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<OutcomeShareViewModel> Outcomes { get; private set; } = [];

    /// <summary>Gets the magic pool now, said.</summary>
    [ObservableProperty]
    public partial string Pool { get; private set; } = "";

    /// <summary>Gets the magic pool after each of the latest runes, the oldest first, which its sparkline draws.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<double> Pools { get; private set; } = [];

    /// <summary>Gets the kamas the run's runes cost, said.</summary>
    [ObservableProperty]
    public partial string Spent { get; private set; } = "";

    /// <summary>Gets what a rune cost on average, said.</summary>
    [ObservableProperty]
    public partial string AverageCost { get; private set; } = "";

    /// <summary>Gets what the prices lack: runes of no price, prices older than a day, or no marketplace at all.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasPriceHint))]
    public partial string PriceHint { get; private set; } = "";

    /// <summary>Gets whether the runes' prices may be asked again now: in the open runes' marketplace, by the smithmagic run between two runes, or by a trip to the nearest one.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RefreshPricesCommand))]
    public partial bool CanRefreshPrices { get; private set; }

    /// <summary>Gets what asking the prices again does, or why it cannot.</summary>
    [ObservableProperty]
    public partial string RefreshPricesTip { get; private set; } = "";

    /// <summary>Gets the refresh's label: in the marketplace open, or by a trip to one (D622).</summary>
    [ObservableProperty]
    public partial string RefreshPricesLabel { get; private set; } = "";

    /// <summary>Gets how old the oldest price of the setup's runes is, said, if one is known (D622).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasPriceAge))]
    public partial string PriceAge { get; private set; } = "";

    /// <summary>Gets the title of what the workspace says while a trip took the item out of the workshop.</summary>
    [ObservableProperty]
    public partial string AwayTitle { get; private set; } = "";

    /// <summary>Gets what the workspace says while a trip took the item out of the workshop.</summary>
    [ObservableProperty]
    public partial string AwayText { get; private set; } = "";

    /// <summary>Gets the kamas the run's purchases cost, said, apart from the runes used (D621).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasBought))]
    public partial string Bought { get; private set; } = "";

    /// <summary>Gets the lots the run bought, the newest first.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasPurchases))]
    public partial IReadOnlyList<PurchaseViewModel> Purchases { get; private set; } = [];

    /// <summary>Gets the trip to the runes' marketplace, a restock's or a price trip's, step by step, while one goes on.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsRestocking), nameof(ShowsEmpty), nameof(ShowsAway))]
    public partial IReadOnlyList<RestockStepViewModel> RestockSteps { get; private set; } = [];

    /// <summary>Gets the lots of the rune bought so far, said: « 2/3 lots », while buying.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasRestockLots))]
    public partial string RestockLots { get; private set; } = "";

    /// <summary>Gets the runes the run passed lately, the newest first.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasRecent))]
    public partial IReadOnlyList<RecentRuneViewModel> Recent { get; private set; } = [];

    /// <summary>Gets what the last run did, once it is over.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSummary))]
    public partial SmithmagicSummaryViewModel? Summary { get; private set; }

    /// <summary>Gets the kamas' glyph.</summary>
    [ObservableProperty]
    public partial IImage? KamasGlyph { get; private set; }

    /// <summary>Gets whether the workshop holds an item whose setup the workspace edits.</summary>
    public bool HasSetup => Setup is not null;

    /// <summary>Gets whether the workspace says no item is in a workshop: none is, and no restock took it out.</summary>
    public bool ShowsEmpty => !HasSetup && !IsRestocking;

    /// <summary>Gets whether the workspace says a restock took the item out, to put it back on its return.</summary>
    public bool ShowsAway => !HasSetup && IsRestocking;

    /// <summary>Gets whether the filter keeps none of the setups saved.</summary>
    public bool HasNoMatch => HasSavedSetups && SavedSetups.Count == 0;

    /// <summary>Gets whether the run passed a rune lately.</summary>
    public bool HasRecent => Recent.Count > 0;

    /// <summary>Gets whether the last run is over and summed up.</summary>
    public bool HasSummary => Summary is not null;

    /// <summary>Gets whether the run bought runes.</summary>
    public bool HasBought => Bought.Length > 0;

    /// <summary>Gets whether the run bought a lot.</summary>
    public bool HasPurchases => Purchases.Count > 0;

    /// <summary>Gets whether a trip to the runes' marketplace goes on.</summary>
    public bool IsRestocking => RestockSteps.Count > 0;

    /// <summary>Gets whether the restock buys lots of a rune now.</summary>
    public bool HasRestockLots => RestockLots.Length > 0;

    /// <summary>Gets whether a picture shows beside what the run does.</summary>
    public bool HasDoingIcon => DoingIcon is not null;

    /// <summary>Gets whether the prices lack something.</summary>
    public bool HasPriceHint => PriceHint.Length > 0;

    /// <summary>Gets whether the age of the oldest price is said.</summary>
    public bool HasPriceAge => PriceAge.Length > 0;

    /// <summary>Initializes a new instance of the <see cref="SmithmagicWorkspaceViewModel"/> class.</summary>
    /// <param name="localizer">The app's texts.</param>
    /// <param name="key">The character.</param>
    /// <param name="toasts">What the app says briefly, if it says.</param>
    /// <param name="exoDefaults">The chance and roll an exo's profit is reckoned with, the craft page's (D632), or <see langword="null"/> for the defaults.</param>
    /// <param name="dialogs">The window's dialogs, which a reset of an object's totals is confirmed in (D641), if the app shows them.</param>
    public SmithmagicWorkspaceViewModel(Localizer localizer, CharacterKey key, Toasts? toasts, ExoDefaults? exoDefaults = null, Dialogs? dialogs = null)
    {
        _localizer = localizer;
        _key = key;
        _toasts = toasts;
        _exoDefaults = exoDefaults ?? new ExoDefaults();
        _dialogs = dialogs;
    }

    /// <summary>Reads the character's workshop and its run again.</summary>
    /// <param name="services">The host's services while it runs, else <see langword="null"/>: what was shown stays.</param>
    /// <param name="bot">The character's bot.</param>
    /// <param name="doing">What the character does now, said, as its tab says it.</param>
    public void Refresh(IServiceProvider? services, BotViewModel bot, string doing)
    {
        ArgumentNullException.ThrowIfNull(bot);

        if (services is not null && _tables is null)
        {
            _tables = services.GetService<GameTables>();
            _setups = services.GetService<SmithmagicSetups>();
            _bots = services.GetService<Bots>();

            // Saved from the app and the bots' threads alike: the list is made again on the next read.
            if (_setups is not null)
                _setups.Changed += (_, _) => Interlocked.Increment(ref _savedVersion);

            _texts = services.GetService<GameTexts>();
            _world = services.GetService<GameWorld>();
            _prices = services.GetService<IItemPrices>();
            _listings = services.GetService<IItemListings>();
            _exoRuns = services.GetService<ExoRuns>();
            _items = services.GetService<SmithmagicItems>();
            _market = services.GetService<IMarketRefresh>();
            _trips = _tables is null ? null : services.GetService<IPriceTrips>();
            _book = new PriceBook(_prices, services.GetService<IItemLotPrices>(), services.GetService<TimeProvider>() ?? TimeProvider.System);
            _recipes = _tables is null ? null : ProfitSources.Optional(() => _tables.Recipes);
            _icons = GameIcons.Of(_tables);
            _time = services.GetService<TimeProvider>() ?? TimeProvider.System;
            KamasGlyph = _icons?.Glyph(GameGlyph.Kamas);
        }

        if (_setups is null || _tables is null)
            return;

        _smithmagic ??= new SmithmagicTables(_tables);

        var says = new GameTextFormatter(_localizer, _world, _texts, _tables);
        // A profile's smithmagic is played by its behavior: the run's panel reads the activity it plays, or last played (D640).
        var run = bot.Bot.Activity is { Activity.Playing: SmithmagicActivity } smithmagic ? smithmagic : null;

        _bot = bot.Bot;
        RefreshSetup(bot.Bot.State, says);
        RefreshSaved(says);
        AllowStart(bot.Bot);
        RefreshRun(run, says, doing);
        RefreshItemTotals(bot.Bot.State, (run?.Activity.Playing as SmithmagicActivity)?.Session);
        RefreshPrices(bot.Bot, run);
    }

    /// <summary>Gets a file name for the setup shown, its item's.</summary>
    /// <returns>The name.</returns>
    public string ExportName()
    {
        var name = Setup?.ItemName ?? "smithmagic";

        return string.Concat(name.Select(letter => Path.GetInvalidFileNameChars().Contains(letter) ? '_' : letter)) + ".json";
    }

    /// <summary>Writes the setup shown, saved or not, to a file.</summary>
    /// <param name="path">The file.</param>
    public void ExportSetup(string path)
    {
        if (Setup is not { } shown)
            return;

        try
        {
            SmithmagicSetups.Export(shown.Setup, path);
            _toasts?.Show(new Toast(_localizer.Format("SetupExported", shown.ItemName), Tone.Success));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            _toasts?.Show(new Toast(_localizer.Format("SaveFailed", exception.Message), Tone.Danger));
        }
    }

    /// <summary>Reads a setup from a file: shown unsaved for the item in the workshop, if it is that item or another of its type, else saved as its own item's.</summary>
    /// <param name="path">The file.</param>
    public void ImportSetup(string path)
    {
        if (_setups is null || _tables is null || _smithmagic is null)
            return;

        SmithmagicSetup imported;

        try
        {
            imported = SmithmagicSetups.Import(path);
        }
        catch (Exception exception) when (exception is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            _toasts?.Show(new Toast(_localizer.Format("SetupNotImported", Path.GetFileName(path)), Tone.Danger));

            return;
        }

        var says = new GameTextFormatter(_localizer, _world, _texts, _tables);

        if (Setup is { } shown && (imported.ItemId == shown.ItemId || TypeOf(imported.ItemId) == shown.TypeId))
        {
            shown.Load(imported);
            _toasts?.Show(new Toast(_localizer.Format("SetupImportedHere", says.Item(imported.ItemId), shown.ItemName), Tone.Success));

            return;
        }

        var ranges = SmithmagicTables.RangesOf(_tables, imported.ItemId);

        if (ranges.Count == 0)
        {
            _toasts?.Show(new Toast(_localizer.Format("SetupNotImported", Path.GetFileName(path)), Tone.Danger));

            return;
        }

        _setups.Save(imported.Reconcile(ranges, _smithmagic.Catalog));
        _toasts?.Show(new Toast(_localizer.Format("SetupImported", says.Item(imported.ItemId)), Tone.Success));
    }

    private int? TypeOf(int itemId)
    {
        return _tables is not null && _tables.Items.TryGetItem(itemId, out var item) ? item.TypeId : null;
    }

    /// <summary>Shows the setup of an item of the bags in the editor, in place of the workshop's, as the queue asks: its chosen one, or one given, or a new one when it has none (D643).</summary>
    /// <param name="itemId">The item, by its identifier in the client's table.</param>
    /// <param name="uid">The object, whose lines the rows show as it is now.</param>
    /// <param name="setupId">The setup to open, or <see langword="null"/> for its chosen one.</param>
    public void Edit(int itemId, int uid, Guid? setupId)
    {
        Keep();
        _editing = (itemId, uid, setupId);
        IsEditingQueued = true;

        // Made again on the next read, for the item asked for.
        Setup = null;
    }

    /// <summary>Shows the workshop's item in the editor again, if it holds one.</summary>
    public void StopEditing()
    {
        if (_editing is null)
            return;

        Keep();
        _editing = null;
        IsEditingQueued = false;
        Setup = null;
    }

    [RelayCommand]
    private void ReturnToQueue()
    {
        StopEditing();
        BackToQueue?.Invoke();
    }

    // A setup changed and not saved is kept while the editor shows another item, as when its item leaves the workshop.
    private void Keep()
    {
        if (Setup is { IsDirty: true } shown)
            _drafts[shown.ItemId] = shown.Setup;
    }

    // The item the editor shows: one of the bags the queue asked for, as the workshop holds it if it does, else the workshop's.
    private ForgeItem? EditedOf(CharacterState state)
    {
        if (_editing is not { } editing)
            return state.Workshop?.Item;

        if (state.Workshop?.Item is { } held && held.InstanceId == editing.Uid)
            return held;

        return state.Inventory.TryGetValue(editing.Uid, out var stack) && stack.ItemId == editing.ItemId
            ? new ForgeItem { TemplateId = stack.ItemId, InstanceId = stack.Uid, Effects = stack.Effects }
            : new ForgeItem { TemplateId = editing.ItemId, InstanceId = editing.Uid };
    }

    private void RefreshSetup(CharacterState state, GameTextFormatter says)
    {
        var item = EditedOf(state);
        var shown = Setup;
        var swapped = shown is not null && shown.ItemId != item?.TemplateId;

        // A setup changed and not saved is kept while its item is out, and said so once, as the item goes.
        if (swapped && shown!.IsDirty && shown.IsSaved)
        {
            _drafts[shown.ItemId] = shown.Setup;
            _toasts?.Show(new Toast(_localizer.Format("SetupDraftKept", shown.ItemName), Tone.Info));
        }

        _workshopItem = item?.TemplateId;

        if (item is null)
        {
            Setup = null;

            return;
        }

        if (shown is null || swapped || !_localizer.Culture.Equals(_setupCulture) || (shown is { IsDirty: false } clean && clean.IsSaved != (_setups!.Find(item.TemplateId) is not null)))
        {
            var ranges = SmithmagicTables.RangesOf(_tables!, item.TemplateId);

            // The language changed: the setup shown is made again in it, its edits with it.
            if (shown is { IsDirty: true } && !swapped)
                _drafts[shown.ItemId] = shown.Setup;

            _setupCulture = _localizer.Culture;
            Setup = ranges.Count is 0 ? null : new ItemSetupViewModel(item.TemplateId, says.Item(item.TemplateId), ranges, _smithmagic!.Catalog, _setups!, (line, range, changed) => RowOf(line, range, changed, says), _localizer, _editing?.SetupId)
            {
                Icon = _icons?.Item(item.TemplateId),
                Level = _tables!.Items.TryGetItem(item.TemplateId, out var known) ? _localizer.Format("ItemLevel", known.Level) : "",
                TypeId = known.TypeId,
                Dialogs = _dialogs,
            };

            if (Setup is { } made && _drafts.Remove(item.TemplateId, out var draft))
                made.Load(draft);
        }

        if (Setup is not { } setup)
            return;

        // Another view, or a queue, may have saved, renamed or deleted one of the item's setups.
        if (Volatile.Read(ref _savedVersion) != _listedVersion)
        {
            _listedVersion = Volatile.Read(ref _savedVersion);
            setup.ListSetups();
        }

        setup.Show(_smithmagic!.ValuesOf(item));
        setup.ShowPauses(_bots?.Delays ?? BotDelays.Measured);

        var held = state.Inventory.Values.Where(stack => _smithmagic.Runes.Contains(stack.ItemId)).GroupBy(stack => stack.ItemId).ToDictionary(stacks => stacks.Key, stacks => stacks.Sum(stack => stack.Quantity));

        foreach (var row in setup.Rows)
            row.ShowStock([.. _smithmagic.Catalog.Where(rune => rune.CharacteristicId == row.Characteristic).Select(rune => StockOf(rune, held.GetValueOrDefault(rune.TemplateId), says))]);

        // The runes a run of the setup may pass, as DofusFM picks them for its lines and targets, each its lot and its cap for a restock (D637).
        setup.ShowRunes([.. setup.Setup.RunesOf(SmithmagicTables.RangesOf(_tables!, setup.ItemId), _smithmagic.Catalog).Select(rune => (rune, _icons?.Item(rune), says.Item(rune), CapTipOf(rune, says)))]);
    }

    private string CapTipOf(int rune, GameTextFormatter says)
    {
        return _prices?.Find(rune) is { } known
            ? _localizer.Format("RestockCapTip", says.Item(rune), Kamas(known.UnitPrice))
            : _localizer.Format("RestockCapNoPriceTip", says.Item(rune));
    }

    private RuneLineRowViewModel RowOf(RuneLine line, NaturalRange range, Action changed, GameTextFormatter says)
    {
        var effect = _smithmagic!.Catalog.FirstOrDefault(rune => rune.CharacteristicId == line.Characteristic && rune.EffectId is not null)?.EffectId;
        var maximum = range.Maximum == 0 ? range.Minimum : range.Maximum;

        // DofusFM's threshold, under which it raises the line before its final pass, as its choice reads it for the floor set:
        // a target past the maximum is its goal up to the maximum, the overmage tried after (D653).
        int? ThresholdOf(int floor)
        {
            return effect is null ? null : DofusFm.MaxForOver(new LinePlan(line.Characteristic, 0, range.Minimum, maximum, Math.Min(floor, maximum)), effect);
        }

        return new RuneLineRowViewModel(line, says.Characteristic(line.Characteristic), _icons?.Characteristic(line.Characteristic), range, ThresholdOf, changed, _localizer);
    }

    private RuneStockViewModel StockOf(RuneDefinition rune, int count, GameTextFormatter says)
    {
        var name = says.Item(rune.TemplateId);
        var price = _prices?.Find(rune.TemplateId) is { } known
            ? _localizer.Format("RunePriceTip", Kamas(known.UnitPrice), Ago.Of(_localizer, "PriceSeen", known.SeenAt, _time.GetUtcNow()))
            : _localizer["RuneNoPriceTip"];

        return new RuneStockViewModel(_icons?.Item(rune.TemplateId), count, count.ToString("N0", _localizer.Culture), _localizer.Format("RuneStockTip", name, count, price));
    }

    private void RefreshSaved(GameTextFormatter says)
    {
        var saved = _setups!.All;
        var filter = SetupFilter.Trim();

        HasSavedSetups = saved.Count > 0;
        SavedCount = saved.Count.ToString(_localizer.Culture);

        // Made again only when the setups, the one shown, the filter or the language changed: read every 250 ms.
        var key = (Volatile.Read(ref _savedVersion), _workshopItem, Setup?.SetupId, Setup?.TypeId, filter, _localizer.Culture);

        if (key == _savedKey)
            return;

        _savedKey = key;
        _saved = saved;

        var here = Setup;

        // Each item's setups follow its name, the item in the workshop's first: the item said once, above its first.
        var rows = saved
            .Select(setup => (Setup: setup, Name: says.Item(setup.ItemId)))
            .Where(pair => filter.Length == 0 || pair.Name.Contains(filter, StringComparison.CurrentCultureIgnoreCase) || pair.Setup.Name.Contains(filter, StringComparison.CurrentCultureIgnoreCase))
            .OrderByDescending(pair => pair.Setup.ItemId == here?.ItemId)
            .ThenBy(pair => pair.Name, StringComparer.Create(_localizer.Culture, true))
            .ThenBy(pair => pair.Setup.ItemId)
            .ToList();

        SavedSetups = [.. rows.Select((pair, index) => SavedOf(pair.Setup, pair.Name, here, index == 0 || rows[index - 1].Setup.ItemId != pair.Setup.ItemId))];
    }

    private SavedSetupViewModel SavedOf(SmithmagicSetup setup, string name, ItemSetupViewModel? here, bool first)
    {
        var known = _tables!.Items.TryGetItem(setup.ItemId, out var item);
        var copyable = here is not null && here.SetupId != setup.Id && known && item.TypeId == here.TypeId;
        var lines = setup.Lines.Count(line => !line.Ignored);

        return new SavedSetupViewModel(setup.ItemId, name, () => _setups!.Delete(setup.Id), () => StartSaved(setup, name), copyable ? () => CopyHere(setup, name) : null)
        {
            SetupName = setup.Name,
            ShowsItem = first,
            Icon = _icons?.Item(setup.ItemId),
            Level = known ? _localizer.Format("ItemLevel", item.Level) : "",
            Detail = string.Join(" · ", new[] { _localizer["Run" + setup.Run], _localizer.Plural("SetupLines", lines) }),
            IsCurrent = here?.SetupId == setup.Id,
            CopyTip = here is null ? "" : _localizer.Format("SetupCopyTip", $"{name} · {setup.Name}", here.ItemName),
        };
    }

    // Whether a run of a saved setup may start: the character idle, connected, not fighting, not taken over, running nothing (D623).
    private void AllowStart(BotActor bot)
    {
        var block = !bot.IsConnected ? "SetupStartOffline"
            : bot.State.IsFighting ? "SetupStartFighting"
            : bot.IsPaused ? "SetupStartTakenOver"
            : bot.IsActing || bot.Activity is { IsOver: false } || _trips?.StepOf(_key) is not null ? "SetupStartBusy"
            : null;

        foreach (var saved in SavedSetups)
            saved.Allow(block is null, block is null ? _localizer.Format("SetupStartTip", $"{saved.Name} · {saved.SetupName}") : _localizer[block]);
    }

    // Starts a run of a saved setup on the first of its item in the bags, or the one in the workshop, which the run takes to the nearest workshop for it (D623).
    private void StartSaved(SmithmagicSetup setup, string name)
    {
        if (_bot is not { } bot || _tables is null || _setups is null)
            return;

        var state = bot.State;
        var inWorkshop = state.Workshop?.Item is { } item && item.TemplateId == setup.ItemId ? item.InstanceId : (int?)null;
        var copies = state.Inventory.Values.Where(stack => stack.ItemId == setup.ItemId && !stack.IsWorn).OrderBy(stack => stack.Uid).ToList();

        if (inWorkshop is null && copies.Count is 0)
        {
            _toasts?.Show(new Toast(_localizer.Format("SetupStartNoItem", name), Tone.Danger));

            return;
        }

        var uid = inWorkshop ?? copies[0].Uid;

        try
        {
            // The run reads its item's chosen setup: the one started becomes it.
            _setups.Choose(setup.Id);
            bot.StartActivity(new SmithmagicActivity(_tables, _setups, _prices, new SmithmagicStart(setup.ItemId, uid), _exoRuns, _texts, _items));
        }
        catch (Exception exception) when (exception is InvalidOperationException or ObjectDisposedException)
        {
            _toasts?.Show(new Toast(_localizer.Format("SetupStartFailed", exception.Message), Tone.Danger));

            return;
        }

        _toasts?.Show(inWorkshop is null && copies.Count > 1
            ? new Toast(_localizer.Format("SetupStartFirstOf", $"{name} · {setup.Name}", copies.Count, uid), Tone.Info)
            : new Toast(_localizer.Format("SetupStarted", $"{name} · {setup.Name}"), Tone.Success));
    }

    private void CopyHere(SmithmagicSetup setup, string name)
    {
        if (Setup is not { } here)
            return;

        here.Load(setup);
        _toasts?.Show(new Toast(_localizer.Format("SetupCopied", name, here.ItemName), Tone.Success));
    }

    private void RefreshRun(ActivityRun? run, GameTextFormatter says, string doing)
    {
        var activity = run?.Activity.Playing as SmithmagicActivity;
        var session = activity?.Session ?? new SmithmagicSession();
        var culture = _localizer.Culture;
        var now = _time.GetUtcNow();

        // A price trip the app started, no run going on: the run's panel follows it, the last run's summary put aside meanwhile.
        var alone = run is { IsOver: false } ? null : _trips?.StepOf(_key);

        IsRunning = run is { IsOver: false };
        Doing = alone is null ? doing : TripDoing(alone, says);
        DoingIcon = alone is { Item: { } read } ? _icons?.Item(read)
            : run is { IsOver: false, Activity.Report.Doing: { } said } && said.Values.FirstOrDefault(value => value.Kind is GameTextKind.Item) is { Kind: GameTextKind.Item } shown ? _icons?.Item((int)shown.Id) : null;
        HasRunes = session.Runes > 0;
        RuneCount = session.Runes.ToString("N0", culture);

        // An exo or overmage run's tries so far, and the kamas its runes cost, beside the runes (D637, D653).
        var tries = Setup is { HasOvermage: true } ? "RunOvermageTries" : "RunExoTries";

        HasExoTries = session.ExoAttempts > 0 || (run is { IsOver: false } && Setup is { IsExo: true } or { HasOvermage: true });
        ExoTries = !HasExoTries ? ""
            : session.ExoKamas > 0 ? _localizer.Format(tries + "Kamas", session.ExoAttempts.ToString("N0", culture), Kamas(session.ExoKamas))
            : _localizer.Format(tries, session.ExoAttempts.ToString("N0", culture));

        var minutes = session.FirstAt is { } first ? ((run is { IsOver: false } ? now : session.LastAt ?? now) - first).TotalMinutes : 0;

        RunesPerMinute = minutes > 0.05 ? _localizer.Format("RunesPerMinute", session.Runes / minutes) : "";

        IReadOnlyList<OutcomeShareViewModel> outcomes = HasRunes ? OutcomesOf(session) : [];

        if (!outcomes.SequenceEqual(Outcomes))
            Outcomes = outcomes;

        Pool = _localizer.Format("PoolNow", (session.Pools.IsEmpty ? 0 : session.Pools[^1]) / 100.0);

        if (!session.Pools.Select(pool => pool / 100.0).SequenceEqual(Pools))
            Pools = [.. session.Pools.Select(pool => pool / 100.0)];

        var priced = session.Runes - session.Unpriced;

        Spent = Kamas(session.KamasSpent);
        _spentKamas = session.KamasSpent;
        AverageCost = priced > 0 ? _localizer.Format("AverageCost", Kamas(session.KamasSpent / priced)) : "";

        Bought = session.KamasBought > 0 ? Kamas(session.KamasBought) : "";

        // Made again only when a lot was bought or the language changed: read every 250 ms.
        if (_purchasesKey != (session.Purchases.Length, culture))
        {
            _purchasesKey = (session.Purchases.Length, culture);
            Purchases = [.. session.Purchases.Take(RecentShown).Select(purchase => PurchaseOf(purchase, says))];
        }

        if (run is { IsOver: false } && session.Workshop is { } walking)
            RefreshWalk(walking);
        else
            RefreshTrip(run is { IsOver: false } ? session.Trip : alone);

        IReadOnlyList<RecentRuneViewModel> recent = [.. session.Steps.Take(RecentShown).Select(step => RecentOf(step, says))];

        if (!recent.SequenceEqual(Recent))
            Recent = recent;

        if (alone is not null || run is not { IsOver: true } over || (session.Runes == 0 && session.End is null))
        {
            Summary = null;
            _summaryKey = null;
        }
        else if (_summaryKey != (over, session, culture, _items?.Version ?? 0))
        {
            // Made once a run, language and change of the objects' totals: what a run over did no longer changes.
            _summaryKey = (over, session, culture, _items?.Version ?? 0);
            Summary = SummaryOf(over, session, says);
        }
    }

    // The totals of the object in the workshop, else of the run's last, over its runs, which a reset forgets (D641).
    private void RefreshItemTotals(CharacterState state, SmithmagicSession? session)
    {
        _itemKey = state.Workshop?.Item is { } item ? new SmithmagicItemKey(item.InstanceId, item.TemplateId)
            : session is { ItemUid: { } uid, ItemId: { } itemId } ? new SmithmagicItemKey(uid, itemId)
            : null;

        var totals = _itemKey is { } key ? _items?.Find(key) : null;

        HasItemTotals = totals is not null;

        if (totals is null)
        {
            _itemTotalsKey = null;
            ItemTotals = "";
            ItemTotalsTip = "";

            return;
        }

        if (_itemTotalsKey == (totals.Key, _items!.Version, _localizer.Culture))
            return;

        _itemTotalsKey = (totals.Key, _items.Version, _localizer.Culture);
        ItemTotals = FiguresOf(totals);
        ItemTotalsTip = _localizer.Format(
            "ItemTotalsTip",
            totals.FirstAt.ToLocalTime().DateTime,
            totals.LastAt.ToLocalTime().DateTime,
            BotViewModel.ElapsedOf(_localizer, totals.Duration),
            totals.Criticals,
            totals.Neutrals,
            totals.Failures);
    }

    // « 1,240 runes · 3,450,000 K · 37 exo tries », the kamas and tries once there are any.
    private string FiguresOf(SmithmagicItemTotals totals)
    {
        var parts = new List<string> { _localizer.Plural("ItemTotalsRunes", totals.Count) };

        if (totals.KamasSpent > 0)
            parts.Add(Kamas(totals.KamasSpent));

        if (totals.ExoAttempts > 0)
            parts.Add(_localizer.Plural("ItemTotalsExo", totals.ExoAttempts));

        return string.Join(" · ", parts);
    }

    // Asked first: the totals forgotten are not got back.
    [RelayCommand(CanExecute = nameof(CanResetItemTotals))]
    private void ResetItemTotals()
    {
        if (_dialogs is null || _items is not { } items || _itemKey is not { } key || items.Find(key) is not { } totals)
            return;

        var name = _tables is null ? "" : new GameTextFormatter(_localizer, _world, _texts, _tables).Item(key.ItemId);

        _dialogs.Ask(new QuestionViewModel(
            _dialogs,
            _localizer["ItemTotalsResetTitle"],
            _localizer.Format("ItemTotalsResetDetail", _localizer.Plural("ItemTotalsRunes", totals.Count), Kamas(totals.KamasSpent), name),
            _localizer["ItemTotalsResetConfirm"],
            _localizer["Cancel"],
            () => items.Reset(key),
            destructive: true));
    }

    // The walk of a run started from a saved setup to a workshop for its item, step by step (D623).
    private void RefreshWalk(WorkshopPhase phase)
    {
        var at = (int)phase;
        IReadOnlyList<RestockStepViewModel> steps = [.. _walkSteps.Select((key, index) => new RestockStepViewModel(_localizer[key], index == at, index < at))];

        if (!steps.SequenceEqual(RestockSteps))
            RestockSteps = steps;

        RestockLots = "";
        AwayTitle = _localizer["WorkshopAwayTitle"];
        AwayText = _localizer["WorkshopAway"];
    }

    private void RefreshTrip(MarketTripStep? step)
    {
        if (step is null)
        {
            RestockSteps = [];
            RestockLots = "";

            return;
        }

        // Leaving and the journey there are one step to the player: to the marketplace. A restock buys, then reads the others' prices.
        var keys = step.Buys ? _restockSteps : _priceSteps;
        var at = step.Phase switch
        {
            MarketTripPhase.Leaving or MarketTripPhase.Travelling => 0,
            MarketTripPhase.Buying => 1,
            MarketTripPhase.Reading => keys.Length - 2,
            _ => keys.Length - 1,
        };
        IReadOnlyList<RestockStepViewModel> steps = [.. keys.Select((key, index) => new RestockStepViewModel(_localizer[key], index == at, index < at))];

        if (!steps.SequenceEqual(RestockSteps))
            RestockSteps = steps;

        RestockLots = step switch
        {
            { Phase: MarketTripPhase.Buying, Total: > 0 } => _localizer.Format("RestockLots", step.Done, step.Total),
            { Phase: MarketTripPhase.Reading, Total: > 0 } => _localizer.Format("TripReadCount", step.Done, step.Total),
            _ => "",
        };
        AwayTitle = _localizer[step.Buys ? "RestockAwayTitle" : "PriceTripAwayTitle"];
        AwayText = _localizer[step.Buys ? "RestockAway" : "PriceTripAway"];
    }

    // What a price trip the app started does now, said as a run says its own.
    private string TripDoing(MarketTripStep step, GameTextFormatter says)
    {
        return step is { Phase: MarketTripPhase.Reading, Item: { } item }
            ? _localizer.Format("PriceTripReading", says.Item(item), step.Done + 1, step.Total)
            : _localizer["PriceTrip" + step.Phase];
    }

    private PurchaseViewModel PurchaseOf(SmithmagicPurchase purchase, GameTextFormatter says)
    {
        var culture = _localizer.Culture;
        var name = says.Item(purchase.Rune);

        return new PurchaseViewModel(
            _icons?.Item(purchase.Rune),
            name,
            "×" + purchase.Quantity.ToString("N0", culture),
            Kamas(purchase.Paid),
            _localizer.Format("PurchaseTip", purchase.Quantity, name, Kamas(purchase.Paid), purchase.At.ToLocalTime().DateTime));
    }

    private IReadOnlyList<OutcomeShareViewModel> OutcomesOf(SmithmagicSession session)
    {
        var culture = _localizer.Culture;

        OutcomeShareViewModel Share(ForgeOutcome outcome, int count)
        {
            return new OutcomeShareViewModel(outcome, outcome.ToString(), count.ToString("N0", culture), ((double)count / Math.Max(session.Runes, 1)).ToString("P0", culture), _localizer["Outcome" + outcome]);
        }

        return [Share(ForgeOutcome.SC, session.Criticals), Share(ForgeOutcome.SN, session.Neutrals), Share(ForgeOutcome.EC, session.Failures)];
    }

    private RecentRuneViewModel RecentOf(SmithmagicStep step, GameTextFormatter says)
    {
        var culture = _localizer.Culture;
        var moved = step.After - step.Before;

        return new RecentRuneViewModel(
            _icons?.Item(step.Rune),
            says.Item(step.Rune),
            says.Characteristic(step.Characteristic),
            $"{step.Before.ToString(culture)} → {step.After.ToString(culture)}",
            moved.ToString("+#;−#;0", culture),
            step.Outcome.ToString(),
            step.Outcome,
            step.Price is { } price ? Kamas(price) : "",
            _localizer.Format("RecentTip", says.Item(step.Rune), says.Characteristic(step.Characteristic), _localizer["Outcome" + step.Outcome], step.At.ToLocalTime().DateTime))
        {
            Moved = moved,
        };
    }

    private SmithmagicSummaryViewModel SummaryOf(ActivityRun run, SmithmagicSession session, GameTextFormatter says)
    {
        var outcome = run.Completion.IsCompletedSuccessfully ? run.Completion.Result : ActivityOutcome.Failed;
        var line = session.EndCharacteristic is { } characteristic ? says.Characteristic(characteristic) : "";
        var (title, tone) = session.End switch
        {
            SmithmagicEnd.Done => (_localizer["SummaryDone"], Tone.Success),
            SmithmagicEnd.ExoFound => (_localizer.Format("SummaryExo", line), Tone.Success),
            SmithmagicEnd.OvermageReached => (_localizer.Format("SummaryOvermage", line), Tone.Success),
            SmithmagicEnd.Dropped => (_localizer.Format("SummaryDropped", line), Tone.Warning),
            SmithmagicEnd.RunesBudget => (_localizer["SummaryRunesBudget"], Tone.Warning),
            SmithmagicEnd.KamasBudget => (_localizer["SummaryKamasBudget"], Tone.Warning),
            SmithmagicEnd.Paused => (_localizer["SummaryPaused"], Tone.Danger),
            SmithmagicEnd.Restock => (_localizer["SummaryRestock"], outcome is ActivityOutcome.Failed ? Tone.Danger : Tone.Warning),
            SmithmagicEnd.Prices => (_localizer["SummaryPrices"], outcome is ActivityOutcome.Failed ? Tone.Danger : Tone.Warning),
            SmithmagicEnd.Workshop => (_localizer["SummaryWorkshop"], Tone.Danger),
            SmithmagicEnd.RuneOut => (_localizer.Format("SummaryRuneOut", line), Tone.Danger),
            SmithmagicEnd.QueueDone => (_localizer["SummaryQueueDone"], Tone.Success),
            _ => outcome is ActivityOutcome.Failed ? (_localizer["SummaryFailed"], Tone.Danger) : (_localizer["SummaryStopped"], Tone.Warning),
        };
        var culture = _localizer.Culture;
        var report = run.Activity.Playing.Report;
        var lines = (report?.Lines ?? []).Select(shown => LineOf(shown, says)).ToList();
        var priced = session.Runes - session.Unpriced;
        var kamas = session.KamasSpent > 0 || priced > 0
            ? _localizer.Format(session.Unpriced > 0 ? "SummaryKamasUnpriced" : "SummaryKamas", Kamas(session.KamasSpent), Kamas(session.KamasSpent / Math.Max(priced, 1)), session.Unpriced)
            : _prices is null ? "" : _localizer.Plural("SummaryNoPrice", session.Unpriced);

        return new SmithmagicSummaryViewModel
        {
            Title = title,
            Detail = report?.Ended is { } ended ? says.Say(ended) : "",
            Tone = tone,
            Figures = _localizer.Format("SummaryFigures", BotViewModel.ElapsedOf(_localizer, (run.EndedAt ?? _time.GetUtcNow()) - run.StartedAt), _localizer.Plural("SummaryRunes", session.Runes)),
            Outcomes = session.Runes > 0 ? OutcomesOf(session) : [],
            Runes =
            [
                .. session.RunesUsed.OrderByDescending(used => used.Value).ThenBy(used => used.Key).Select(used => new UsedRuneViewModel(
                    _icons?.Item(used.Key),
                    says.Item(used.Key),
                    "×" + used.Value.ToString("N0", culture),
                    _prices?.Find(used.Key) is { } price ? Kamas(price.UnitPrice * used.Value) : "")),
            ],
            Kamas = kamas,
            Exo = session.ExoAttempts > 0 ? _localizer.Format(session.End is SmithmagicEnd.OvermageReached || Setup is { HasOvermage: true } ? "SummaryOvermageTries" : "SummaryExoTries", session.ExoAttempts.ToString("N0", culture), Kamas(session.ExoKamas)) : "",
            ItemTotals = session is { ItemUid: { } uid, ItemId: { } itemId } && _items?.Find(new SmithmagicItemKey(uid, itemId)) is { } totals ? _localizer.Format("ItemTotals", FiguresOf(totals)) : "",
            Purchases =
            [
                .. session.Purchases.GroupBy(purchase => purchase.Rune).OrderByDescending(bought => bought.Sum(purchase => purchase.Quantity)).ThenBy(bought => bought.Key).Select(bought => new UsedRuneViewModel(
                    _icons?.Item(bought.Key),
                    says.Item(bought.Key),
                    "×" + bought.Sum(purchase => purchase.Quantity).ToString("N0", culture),
                    Kamas(bought.Sum(purchase => purchase.Paid)))),
            ],
            Bought = session.KamasBought > 0 ? _localizer.Format("SummaryBought", Kamas(session.KamasBought), _localizer.Plural("SummaryLots", session.Purchases.Length)) : "",
            Lines = lines,
            Reached = lines.Count > 0 ? _localizer.Format("LinesReached", lines.Count(shown => shown.IsReached), lines.Count) : "",
        };
    }

    private SummaryLineViewModel LineOf(ActivityLine line, GameTextFormatter says)
    {
        var culture = _localizer.Culture;
        var characteristic = line.Name.Values.FirstOrDefault(value => value.Kind is GameTextKind.Characteristic);
        var value = line.Goal is { } goal ? $"{line.Value.ToString(culture)} / {goal.ToString(culture)}" : line.Value.ToString(culture);

        return new SummaryLineViewModel(characteristic.Kind is GameTextKind.Characteristic ? _icons?.Characteristic((int)characteristic.Id) : null, says.Say(line.Name), value, line.Goal is not { } target || line.Value >= target);
    }

    private void RefreshPrices(BotActor bot, ActivityRun? run)
    {
        var inPlace = InPlace(bot);
        var asks = run is { IsOver: false, Activity.Playing: SmithmagicActivity activity } ? activity : null;
        var (can, tip) = (_market, _trips) switch
        {
            (null, null) => (false, "PricesRefreshUnavailable"),
            _ when !bot.IsConnected => (false, "PricesRefreshOffline"),
            _ when bot.State.IsFighting => (false, "PricesRefreshFighting"),
            _ when RunesToPrice().Count is 0 => (false, "PricesRefreshNoRunes"),
            _ when inPlace => (true, "PricesRefreshTip"),
            (_, null) => (false, "PricesRefreshClosed"),
            _ when asks is { IsRefreshAsked: true } => (false, "PricesRefreshAsked"),
            _ when asks is not null => (true, "PricesRefreshBetweenRunes"),
            _ when _trips?.BlockOf(_key) is { } block => (false, "PricesRefreshBlocked" + block),
            _ => (true, "PricesRefreshTrip"),
        };

        CanRefreshPrices = can;
        RefreshPricesTip = _localizer[tip];
        RefreshPricesLabel = _localizer[inPlace || _trips is null ? "PricesRefresh" : "PricesRefreshAway"];

        if (_prices is null)
        {
            PriceHint = _localizer["PricesUnavailable"];
            PriceAge = "";

            return;
        }

        // The setup shown, else every setup saved: the oldest price said, and those missing or older than the setup allows.
        var now = _time.GetUtcNow();
        var hours = Math.Max(1, (Setup?.Setup ?? new SmithmagicSetup { ItemId = 0 }).PricesMaxHours);
        IReadOnlyList<int> runes = Setup is { } setup ? setup.Setup.RunesOf(SmithmagicTables.RangesOf(_tables!, setup.ItemId), _smithmagic!.Catalog) : [.. RunesToPrice()];
        var known = runes.Select(rune => _prices.Find(rune)).OfType<ItemPrice>().ToList();
        var unknown = runes.Count - known.Count;
        var stale = known.Count(price => now - price.SeenAt > TimeSpan.FromHours(hours));
        var parts = new List<string>();

        if (unknown > 0)
            parts.Add(_localizer.Plural("PricesUnknown", unknown));

        if (stale > 0)
            parts.Add(_localizer.Format(stale is 1 ? "PricesStaleOne" : "PricesStaleOther", stale, hours));

        PriceHint = string.Join(" · ", parts);
        RefreshCraftCost();
        RefreshExoProfit();
        PriceAge = known.MinBy(price => price.SeenAt) is { } oldest ? _localizer.Format("PricesOldest", Ago.Of(_localizer, "PriceSeen", oldest.SeenAt, now)) : "";
    }

    // The item's own craft at the marketplace's prices, small in the header, and with the runes the run spent (D625).
    private void RefreshCraftCost()
    {
        if (Setup is not { } setup)
            return;

        if (_recipes?.Find(setup.ItemId) is null || _book is null)
        {
            setup.CraftCost = "";
            setup.CraftCostTip = "";

            return;
        }

        var plan = CraftPlanner.Plan(_recipes, setup.ItemId, 1, _book.LotsOf, new HashSet<int>());

        setup.CraftCost = plan.IsComplete
            ? _localizer.Format("WorkshopCraftCost", Kamas(plan.KnownCost), Kamas(plan.KnownCost + _spentKamas))
            : _localizer.Format("WorkshopCraftCostPartial", Kamas(plan.KnownCost));
        setup.CraftCostTip = _localizer["WorkshopCraftCostTip"];
    }

    // The exo aimed at against the marketplace, beside the craft (D632): the cheapest object with it, what making it costs,
    // the margin, the base's roll and how old the listing is.
    private void RefreshExoProfit()
    {
        if (Setup is not { } setup)
            return;

        setup.ExoChanceDefault = (_exoDefaults.Chance / 100).ToString("0.##%", _localizer.Culture);
        setup.ExoMinimumRollDefault = (_exoDefaults.MinimumRoll / 100d).ToString("P0", _localizer.Culture);

        var shown = setup.Setup;
        var ranges = SmithmagicTables.RangesOf(_tables!, setup.ItemId);
        var stat = new ExoStat((int)shown.Exo, true);

        // A host that keeps no listing says nothing of the marketplace: a standard run has no exo to price.
        if (!setup.IsExo || _listings is null || _book is null || _smithmagic is null || !ExoListing.CanExo(ranges, stat.Characteristic))
        {
            setup.ExoProfit = "";
            setup.ExoProfitTip = "";
            setup.IsExoProfitable = false;
            setup.IsExoLoss = false;

            return;
        }

        var listing = _listings.Find(setup.ItemId);
        ExoListing? read = null;

        if (listing is not null)
        {
            if (_exoRead is not { } known || !ReferenceEquals(known.Listing, listing))
                _exoRead = (listing, ExoListing.Read(listing, ranges, _smithmagic.SignedEffects));

            read = _exoRead.Value.Read;
        }

        var says = new GameTextFormatter(_localizer, _world, _texts, _tables);
        var quote = ExoProfit.Quote(setup.ItemId, read, stat, ranges, _smithmagic.Catalog, _book.UnitOf, _exoDefaults, shown, _exoRuns);
        var name = ExoProfit.NameOf(_localizer, says, stat);
        var now = _time.GetUtcNow();
        var none = "—";

        setup.ExoProfitTip = ExoProfit.TipOf(_localizer, says, quote, name, read?.SeenAt, now);
        setup.IsExoProfitable = quote.Margin > 0;
        setup.IsExoLoss = quote.Margin < 0;

        if (read is null)
        {
            setup.ExoProfit = _localizer.Format("ExoChipNeverSeen", name);

            return;
        }

        var parts = new List<string>
        {
            _localizer.Format("ExoChipListed", name, quote.Listed is { } listed ? Kamas(listed.Price) : none),
            _localizer.Format("ExoChipCost", quote.Cost is { } cost ? Kamas(cost) : none),
        };

        if (quote.Margin is { } margin)
            parts.Add(_localizer.Format("ExoChipMargin", ExoProfit.MarginOf(_localizer, margin), quote.MarginRate?.ToString("P0", _localizer.Culture) ?? none));

        parts.Add(_localizer.Format("ExoChipBase", quote.MinimumRoll.ToString("P0", _localizer.Culture)));

        if (quote.Rate is { } rate)
            parts.Add(_localizer.Format("ExoChipRuns", _localizer.Plural("ExoTries", rate.Attempts)));

        parts.Add(Ago.Of(_localizer, "PriceSeen", read.SeenAt, now));
        setup.ExoProfit = string.Join(" · ", parts);
    }

    // Whether the character has the runes' marketplace open to buy from, which is asked in place.
    private bool InPlace(BotActor bot)
    {
        return _market?.CanRefresh(_key) is true && bot.State.Marketplace?.Sells(RuneMarketplaces.RuneType) is true;
    }

    // The runes the setup shown and every setup saved may pass, each once: those a refresh asks (D637).
    private HashSet<int> RunesToPrice()
    {
        if (_smithmagic is null || _tables is null)
            return [];

        return [.. (Setup is { } setup ? _saved.Append(setup.Setup) : _saved).SelectMany(saved => saved.RunesOf(SmithmagicTables.RangesOf(_tables, saved.ItemId), _smithmagic.Catalog))];
    }

    [RelayCommand(CanExecute = nameof(CanRefreshPrices))]
    private async Task RefreshPricesAsync()
    {
        if (_bot is not { } bot)
            return;

        var runes = RunesToPrice();

        // In the marketplace open, at once; in a run, between two runes; else by a trip to the nearest one and back (D622).
        if (InPlace(bot) && _market is not null)
        {
            try
            {
                var recorded = await _market.RefreshAsync(_key, runes, CancellationToken.None);

                _toasts?.Show(new Toast(_localizer.Format("PricesRefreshed", recorded, runes.Count), Tone.Success));
            }
            catch (InvalidOperationException)
            {
                _toasts?.Show(new Toast(_localizer["PricesRefreshClosed"], Tone.Warning));
            }
        }
        else if (bot.Activity is { IsOver: false, Activity.Playing: SmithmagicActivity activity })
        {
            activity.RefreshPrices(runes);
            CanRefreshPrices = false;
            RefreshPricesTip = _localizer["PricesRefreshAsked"];
            _toasts?.Show(new Toast(_localizer["PricesRefreshQueued"], Tone.Info));
        }
        else if (_trips is not null)
        {
            var result = await _trips.RunAsync(_key, runes, CancellationToken.None);

            _toasts?.Show(result.End is { } end
                ? new Toast(_localizer["PriceTripEnd" + end], Tone.Warning)
                : new Toast(_localizer.Format("PricesRefreshed", result.Recorded, result.Asked), Tone.Success));
        }
    }

    private string Kamas(long kamas)
    {
        return _localizer.Format("KamasAmount", kamas);
    }

    partial void OnSetupFilterChanged(string value)
    {
        if (_setups is null || _tables is null)
            return;

        RefreshSaved(new GameTextFormatter(_localizer, _world, _texts, _tables));

        if (_bot is { } bot)
            AllowStart(bot);
    }
}
