using System.Collections.Frozen;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using D3B.App.Localization;
using D3B.App.ViewModels.Market;
using D3B.Bot.Market;
using D3B.Bot.Smithmagic;

namespace D3B.App.ViewModels.Crafting;

/// <summary>The craft page's exos tab: every exo and overmage of the equipment the filters keep, the cheapest object with it, what making it costs and the margin, sorted by any column (D618).</summary>
/// <remarks>
/// <para>
/// A row is an item and a stat: each exo the item can take, and each overmage an object listed of it has. Its figures are
/// the item's last listing read against its lines (<see cref="ExoListing"/>) and the runes' prices (<see cref="ExoQuote"/>),
/// the chance and the base's roll the tab's unless the item's setup or its recorded runs say otherwise. An item never
/// listed has no row: it is counted, and the trips fetch it.
/// </para>
/// <para>
/// A row whose cost or cheapest object is unknown goes after the others whichever way a figure it lacks is sorted. The
/// marketplace's tax is not counted.
/// </para>
/// </remarks>
internal sealed partial class ExoRankingViewModel : ObservableObject
{
    /// <summary>How many rows the tab shows at most, the first of the order chosen.</summary>
    public const int RowsShown = 150;

    /// <summary>The stats' filter value that keeps every overmage.</summary>
    public const int Overmages = 0;

    private const int LevelCap = 200;

    // The equipment's types, measured on 3.7.14.18 (client.md, Smithmagic): amulets, rings, belts, boots, hats, cloaks, shields.
    private static readonly int[] _equipment = [1, 9, 10, 11, 16, 17, 82];

    // The weapons' types: bows, wands, staffs, daggers, swords, hammers, shovels, axes, scythes, lances.
    private static readonly int[] _weapons = [2, 3, 4, 5, 6, 7, 8, 19, 22, 271];

    private readonly Localizer _localizer;
    private readonly Action<int> _open;
    private readonly Action<ExoFilter>? _changed;
    private readonly ExoDefaults _defaults;
    private readonly HashSet<int> _types;
    private readonly HashSet<int> _stats;
    private readonly Dictionary<int, (ItemListing Listing, ExoListing Read)> _reads = [];
    private ProfitSources? _sources;
    private SmithmagicTables? _smithmagic;
    private GameIcons? _icons;
    private GameTextFormatter? _says;
    private Entry[] _entries = [];
    private CultureInfo? _culture;
    private ProfitCharacterViewModel? _character;
    private string _signature = "";
    private int _setupsVersion;
    private IReadOnlyList<int> _needed = [];
    private IReadOnlyList<int> _all = [];
    private IReadOnlyList<int> _items = [];

    /// <summary>Gets the chips of the common types: every type, each equipment's, the weapons'.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<CraftChoiceViewModel> Chips { get; private set; } = [];

    /// <summary>Gets the chips of the stats: every one, each exo, the overmages.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<CraftChoiceViewModel> StatChips { get; private set; } = [];

    /// <summary>Gets or sets the lowest level kept, as typed.</summary>
    [ObservableProperty]
    public partial string MinLevelText { get; set; }

    /// <summary>Gets or sets the highest level kept, as typed.</summary>
    [ObservableProperty]
    public partial string MaxLevelText { get; set; }

    /// <summary>Gets or sets the least roll of a base, in percent, as typed.</summary>
    [ObservableProperty]
    public partial string MinimumRollText { get; set; }

    /// <summary>Gets or sets the chance an exo rune takes, in percent, as typed.</summary>
    [ObservableProperty]
    public partial string ChanceText { get; set; }

    /// <summary>Gets or sets what the items' names contain.</summary>
    [ObservableProperty]
    public partial string Search { get; set; }

    /// <summary>Gets the column the rows are sorted by.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SortsByName), nameof(SortsByLevel), nameof(SortsByType), nameof(SortsByStat), nameof(SortsByListed), nameof(SortsByBase))]
    [NotifyPropertyChangedFor(nameof(SortsByCost), nameof(SortsByMargin), nameof(SortsByMarginRate), nameof(SortsBySoldMonth))]
    public partial ExoSort Sort { get; private set; }

    /// <summary>Gets whether the rows go from the least.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SortArrow))]
    public partial bool IsAscending { get; private set; }

    /// <summary>Gets the rows, the first <see cref="RowsShown"/> of the order chosen.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<ExoRowViewModel> Rows { get; private set; } = [];

    /// <summary>Gets how many rows the filters keep, said.</summary>
    [ObservableProperty]
    public partial string Summary { get; private set; } = "";

    /// <summary>Gets the items never listed and the runes' prices missing or old, said, or an empty text.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasIssues))]
    public partial string Issues { get; private set; } = "";

    /// <summary>Gets whether no row passes the filters.</summary>
    [ObservableProperty]
    public partial bool IsEmpty { get; private set; }

    /// <summary>Gets the price trips of the tab: the items kept and the runes their rows need, every one again, the items' histories (D614).</summary>
    public PriceFetchesViewModel Fetches { get; }

    /// <summary>Gets the filters, the reckoning and the sort as they stand.</summary>
    public ExoFilter Filter => new()
    {
        Types = [.. _types.Order()],
        MinLevel = Level(MinLevelText, 1),
        MaxLevel = Level(MaxLevelText, LevelCap),
        Stats = [.. _stats.Order()],
        MinimumRoll = int.TryParse(MinimumRollText, NumberStyles.Integer, _localizer.Culture, out var roll) ? Math.Clamp(roll, 0, 100) : ExoDefaults.DefaultMinimumRoll,
        Chance = decimal.TryParse(ChanceText, NumberStyles.Number, _localizer.Culture, out var chance) && chance > 0 ? Math.Min(chance, 100) : ExoDefaults.DefaultChance,
        Search = Search.Trim(),
        Sort = Sort,
        Ascending = IsAscending,
    };

    /// <summary>Gets whether an item was never listed or a rune's price is missing or old.</summary>
    public bool HasIssues => Issues.Length > 0;

    /// <summary>Gets the arrow beside the column sorted by.</summary>
    public string SortArrow => IsAscending ? "▲" : "▼";

    /// <summary>Gets whether the rows go by name.</summary>
    public bool SortsByName => Sort is ExoSort.Name;

    /// <summary>Gets whether they go by level.</summary>
    public bool SortsByLevel => Sort is ExoSort.Level;

    /// <summary>Gets whether they go by type.</summary>
    public bool SortsByType => Sort is ExoSort.Type;

    /// <summary>Gets whether they go by stat.</summary>
    public bool SortsByStat => Sort is ExoSort.Stat;

    /// <summary>Gets whether they go by the cheapest object with the stat.</summary>
    public bool SortsByListed => Sort is ExoSort.Listed;

    /// <summary>Gets whether they go by the base's price.</summary>
    public bool SortsByBase => Sort is ExoSort.Base;

    /// <summary>Gets whether they go by cost.</summary>
    public bool SortsByCost => Sort is ExoSort.Cost;

    /// <summary>Gets whether they go by margin.</summary>
    public bool SortsByMargin => Sort is ExoSort.Margin;

    /// <summary>Gets whether they go by the margin over the cost.</summary>
    public bool SortsByMarginRate => Sort is ExoSort.MarginRate;

    /// <summary>Gets whether they go by the month's sales.</summary>
    public bool SortsBySoldMonth => Sort is ExoSort.SoldMonth;

    /// <summary>Initializes a new instance of the <see cref="ExoRankingViewModel"/> class.</summary>
    /// <param name="localizer">The app's texts.</param>
    /// <param name="toasts">What the app says briefly, if it says.</param>
    /// <param name="open">Shows an item's craft on the page's first tab.</param>
    /// <param name="defaults">The chance and roll the workspace reckons with too, which the tab sets.</param>
    /// <param name="filter">The filters and sort remembered, or <see langword="null"/> for the defaults.</param>
    /// <param name="changed">Remembers the filters and sort each time they change, if the app remembers them.</param>
    public ExoRankingViewModel(Localizer localizer, Toasts? toasts, Action<int> open, ExoDefaults defaults, ExoFilter? filter = null, Action<ExoFilter>? changed = null)
    {
        filter ??= new ExoFilter();
        _localizer = localizer;
        _open = open;
        _defaults = defaults;
        _types = [.. filter.Types];
        _stats = [.. filter.Stats];

        // First: each text set below reads the filter, the search with it.
        Search = filter.Search;
        MinLevelText = filter.MinLevel.ToString(CultureInfo.InvariantCulture);
        MaxLevelText = filter.MaxLevel.ToString(CultureInfo.InvariantCulture);
        MinimumRollText = filter.MinimumRoll.ToString(localizer.Culture);
        ChanceText = filter.Chance.ToString(localizer.Culture);

        var known = Enum.IsDefined(filter.Sort);

        Sort = known ? filter.Sort : ExoSort.Margin;
        IsAscending = known && filter.Ascending;
        defaults.Chance = filter.Chance;
        defaults.MinimumRoll = filter.MinimumRoll;
        _changed = changed;
        Fetches = new PriceFetchesViewModel(localizer, toasts, () =>
        {
            _signature = "";
            Refresh(_character);
        });
    }

    /// <summary>Reads its sources: the host's, or a test's.</summary>
    /// <param name="sources">The sources.</param>
    public void Use(ProfitSources sources)
    {
        ArgumentNullException.ThrowIfNull(sources);

        _sources = sources;
        // A pack of no effects or no forgemagus types has no exo to rank: the tab stays empty.
        _smithmagic = ProfitSources.Optional(() => new SmithmagicTables(sources.Tables));
        _icons = GameIcons.Of(sources.Tables);
        _reads.Clear();
        _culture = null;
        _signature = "";

        // Saved from the app and the bots' threads alike: the rows are made again on the next read.
        if (sources.Setups is { } setups)
            setups.Changed += (_, _) => Interlocked.Increment(ref _setupsVersion);
    }

    /// <summary>Makes the rows again when a filter, the sort, a price, a listing, a run or the language changed, and the trips in any case.</summary>
    /// <param name="character">The character whose trips fetch the prices, if one is chosen.</param>
    public void Refresh(ProfitCharacterViewModel? character)
    {
        _character = character;

        if (_sources is null || _smithmagic is null)
            return;

        if (!_localizer.Culture.Equals(_culture))
            NameEntries();

        var prices = _sources.Prices;
        var filter = Filter;
        var signature = string.Join('|', string.Join(',', filter.Types), filter.MinLevel, filter.MaxLevel, string.Join(',', filter.Stats), filter.MinimumRoll, filter.Chance, filter.Search, filter.Sort, filter.Ascending,
            _localizer.Culture.Name, prices.Version, prices.Now.Ticks / TimeSpan.TicksPerHour, _sources.ExoRuns?.Version, Volatile.Read(ref _setupsVersion));

        if (signature != _signature)
        {
            _signature = signature;
            Rank(filter);
        }

        Fetches.Update(_sources.Trips, character, _needed, _all, _localizer["ExoFetchNothing"], _items, prices);
    }

    private static int Compare<T>(T? a, T? b, bool ascending)
        where T : struct, IComparable<T>
    {
        // A figure unknown goes last whichever way the column goes.
        return (a, b) switch
        {
            (null, null) => 0,
            (null, _) => 1,
            (_, null) => -1,
            _ => ascending ? a.Value.CompareTo(b.Value) : b.Value.CompareTo(a.Value),
        };
    }

    private int Level(string text, int fallback)
    {
        return int.TryParse(text, NumberStyles.Integer, _localizer.Culture, out var level) ? Math.Clamp(level, 0, LevelCap) : fallback;
    }

    private GameTextFormatter Says()
    {
        return _says ??= new GameTextFormatter(_localizer, _sources?.World, _sources?.Texts, _sources?.Tables);
    }

    // The items a smith forges, of lines, named in the language, with the exos each can take, and the chips.
    private void NameEntries()
    {
        _says = null;
        _culture = _localizer.Culture;

        var says = Says();
        var tables = _sources!.Tables;
        var forgemagus = ProfitSources.Optional(() => tables.Forgemagus);
        var catalog = _smithmagic!.Catalog;
        var exos = Enum.GetValues<ExoTarget>().Select(exo => (int)exo).Where(exo => catalog.Any(rune => rune.CharacteristicId == exo && rune.Tier is RuneTier.Normal)).ToArray();
        var typeNames = new Dictionary<int, string>();
        var entries = new List<Entry>();

        foreach (var item in tables.Items.Items.Span)
        {
            if (forgemagus is null || !forgemagus.TryGetSkill(item.TypeId, out _))
                continue;

            var ranges = SmithmagicTables.RangesOf(tables, item.Id);

            if (ranges.Count is 0)
                continue;

            if (!typeNames.ContainsKey(item.TypeId))
                typeNames[item.TypeId] = says.ItemType(item.TypeId);

            entries.Add(new Entry(item.Id, says.Item(item.Id), item.Level, item.TypeId, typeNames[item.TypeId], ranges, [.. exos.Where(exo => ExoListing.CanExo(ranges, exo))]));
        }

        _entries = [.. entries];

        var names = StringComparer.Create(_localizer.Culture, true);
        var used = _entries.Select(entry => entry.TypeId).ToFrozenSet();
        var chips = new List<CraftChoiceViewModel> { new([], _localizer["CraftBatchEveryType"], ChooseType) };

        chips.AddRange(_equipment.Where(used.Contains).Select(type => new CraftChoiceViewModel([type], typeNames[type], ChooseType)));

        if (_weapons.Where(used.Contains).ToArray() is { Length: > 0 } weapons)
            chips.Add(new CraftChoiceViewModel(weapons, _localizer["CraftBatchWeapons"], ChooseType));

        Chips = chips;

        var stats = new List<CraftChoiceViewModel> { new([], _localizer["ExoEveryStat"], ChooseStat) };

        stats.AddRange(exos.Select(exo => new CraftChoiceViewModel([exo], _localizer["Exo" + (ExoTarget)exo], ChooseStat)));
        stats.Add(new CraftChoiceViewModel([Overmages], _localizer["ExoOvermages"], ChooseStat));
        StatChips = stats;
        MarkChoices();
    }

    private void MarkChoices()
    {
        foreach (var choice in Chips)
            choice.IsSelected = choice.Ids.Count == 0 ? _types.Count == 0 : choice.Ids.All(_types.Contains);

        foreach (var choice in StatChips)
            choice.IsSelected = choice.Ids.Count == 0 ? _stats.Count == 0 : choice.Ids.All(_stats.Contains);
    }

    private void Rank(ExoFilter filter)
    {
        var sources = _sources!;
        var prices = sources.Prices;
        var catalog = _smithmagic!.Catalog;
        var kept = _entries.Where(entry => IsKept(entry, filter)).ToList();
        var lines = new List<Line>();
        var unlisted = new List<int>();
        var runes = new HashSet<int>();
        var now = prices.Now;

        foreach (var entry in kept)
        {
            if (ReadOf(entry) is not { } read)
            {
                unlisted.Add(entry.ItemId);

                continue;
            }

            var setup = sources.Setups?.Find(entry.ItemId);
            var history = sources.History?.Of(entry.ItemId);
            var stats = entry.Exos.Select(exo => new ExoStat(exo, true)).Concat(read.Stats.Where(stat => !stat.IsExo));

            foreach (var stat in stats.Where(IsKept))
            {
                var quote = ExoProfit.Quote(entry.ItemId, read, stat, entry.Ranges, catalog, prices.UnitOf, _defaults, setup, sources.ExoRuns);

                lines.Add(new Line(entry, stat, ExoProfit.NameOf(_localizer, Says(), stat), quote, read.SeenAt, history?.Sold(ItemHistory.Month)));

                if (quote.Rune is { } rune)
                    runes.Add(rune.TemplateId);
            }

            // The lines' runes, whose cheapest weight restores what an exo rune takes.
            foreach (var range in entry.Ranges.Where(range => ExoListing.TopOf(range) > 0))
                runes.UnionWith(catalog.Where(rune => rune.CharacteristicId == range.CharacteristicId).Select(rune => rune.TemplateId));
        }

        lines.Sort(OrderOf(filter.Sort, filter.Ascending));
        Rows = [.. lines.Take(RowsShown).Select(line => RowOf(line, now))];
        IsEmpty = lines.Count == 0;
        Summary = lines.Count > RowsShown
            ? _localizer.Format("ExoSummaryMore", RowsShown, lines.Count.ToString("N0", _localizer.Culture))
            : _localizer.Plural("ExoSummary", lines.Count);
        RefreshFetchLists(kept, unlisted, runes);
    }

    private bool IsKept(Entry entry, ExoFilter filter)
    {
        return (_types.Count == 0 || _types.Contains(entry.TypeId))
            && entry.Level >= filter.MinLevel && entry.Level <= filter.MaxLevel
            && (filter.Search.Length == 0 || entry.Name.Contains(filter.Search, StringComparison.CurrentCultureIgnoreCase));
    }

    private bool IsKept(ExoStat stat)
    {
        return _stats.Count == 0 || _stats.Contains(stat.IsExo ? stat.Characteristic : Overmages);
    }

    // The item's listing read once until another is recorded.
    private ExoListing? ReadOf(Entry entry)
    {
        if (_sources!.Listings?.Find(entry.ItemId) is not { } listing)
            return null;

        if (_reads.TryGetValue(entry.ItemId, out var known) && ReferenceEquals(known.Listing, listing))
            return known.Read;

        var read = ExoListing.Read(listing, entry.Ranges, _smithmagic!.SignedEffects);

        _reads[entry.ItemId] = (listing, read);

        return read;
    }

    private Comparison<Line> OrderOf(ExoSort sort, bool ascending)
    {
        var names = StringComparer.Create(_localizer.Culture, true);

        int By(Line a, Line b)
        {
            return sort switch
            {
                ExoSort.Name => ascending ? names.Compare(a.Entry.Name, b.Entry.Name) : names.Compare(b.Entry.Name, a.Entry.Name),
                ExoSort.Level => ascending ? a.Entry.Level.CompareTo(b.Entry.Level) : b.Entry.Level.CompareTo(a.Entry.Level),
                ExoSort.Type => ascending ? names.Compare(a.Entry.TypeName, b.Entry.TypeName) : names.Compare(b.Entry.TypeName, a.Entry.TypeName),
                ExoSort.Stat => ascending ? names.Compare(a.StatName, b.StatName) : names.Compare(b.StatName, a.StatName),
                ExoSort.Listed => Compare(a.Quote.Listed?.Price, b.Quote.Listed?.Price, ascending),
                ExoSort.Base => Compare(a.Quote.Base?.Price, b.Quote.Base?.Price, ascending),
                ExoSort.Cost => Compare(a.Quote.Cost, b.Quote.Cost, ascending),
                ExoSort.MarginRate => Compare(a.Quote.MarginRate, b.Quote.MarginRate, ascending),
                ExoSort.SoldMonth => Compare(a.SoldMonth, b.SoldMonth, ascending),
                _ => Compare(a.Quote.Margin, b.Quote.Margin, ascending),
            };
        }

        // A row whose cost or cheapest object is unknown goes last, whatever the column; then by name, item and stat.
        return (a, b) =>
        {
            var complete = a.Quote.IsComplete.CompareTo(b.Quote.IsComplete);

            if (complete != 0)
                return -complete;

            var by = By(a, b);

            if (by != 0)
                return by;

            var name = names.Compare(a.Entry.Name, b.Entry.Name);

            if (name != 0)
                return name;

            var item = a.Entry.ItemId.CompareTo(b.Entry.ItemId);

            return item != 0 ? item : names.Compare(a.StatName, b.StatName);
        };
    }

    private ExoRowViewModel RowOf(Line line, DateTimeOffset now)
    {
        var culture = _localizer.Culture;
        var quote = line.Quote;
        var none = "—";
        var tip = $"{line.Entry.Name} · {line.StatName}\n{ExoProfit.TipOf(_localizer, Says(), quote, line.StatName, line.SeenAt, now)}";

        if (_sources!.Recipes?.Find(line.Entry.ItemId) is not null)
            tip += "\n" + _localizer["CraftBatchOpenTip"];

        return new ExoRowViewModel(_open)
        {
            ItemId = line.Entry.ItemId,
            Name = line.Entry.Name,
            Icon = _icons?.Item(line.Entry.ItemId),
            Level = line.Entry.Level.ToString(culture),
            Type = line.Entry.TypeName,
            Stat = line.StatName,
            IsOvermage = !line.Stat.IsExo,
            Listed = quote.Listed is { } listed ? KamasText.Of(_localizer, listed.Price) : none,
            Base = quote.Base is { } bought ? KamasText.Of(_localizer, bought.Price) : none,
            Cost = quote.Cost is { } cost ? KamasText.Of(_localizer, cost) : none,
            Margin = quote.Margin is { } margin ? ExoProfit.MarginOf(_localizer, margin) : none,
            MarginRate = quote.MarginRate is { } rate ? rate.ToString("P0", culture) : none,
            SoldMonth = line.SoldMonth is { } sold ? sold.ToString("N0", culture) : none,
            Tip = tip,
            IsIncomplete = quote.Cost is null,
            IsUnlisted = quote.Listed is null,
            IsUnknownSales = line.SoldMonth is null,
            IsProfitable = quote.Margin > 0,
            IsLoss = quote.Margin < 0,
        };
    }

    // The trips' lists (D614): the items kept, those never listed or listed long ago first, and the runes their rows need.
    private void RefreshFetchLists(List<Entry> kept, List<int> unlisted, HashSet<int> runes)
    {
        var sources = _sources!;
        var prices = sources.Prices;
        var now = prices.Now;

        double? ValueOf(int itemId)
        {
            return prices.UnitOf(itemId);
        }

        var items = kept.Select(entry => entry.ItemId).ToList();
        var oldListings = items.Where(item => sources.Listings?.Find(item) is { } listing && now - listing.SeenAt > PriceBook.StaleAfter).ToList();
        var missingRunes = runes.Where(rune => prices.SeenAt(rune) is null).ToList();
        var oldRunes = runes.Where(prices.IsStale).ToList();
        var unknownSales = sources.History is not null ? items.Where(item => !unlisted.Contains(item) && sources.History.Of(item) is null).ToList() : [];

        // A trip reads each item's history right after its price (D613): an item lacking only its history is fetched too.
        _needed = PriceFetchesViewModel.Ranked(unlisted.Concat(oldListings).Concat(unknownSales).Concat(missingRunes).Concat(oldRunes).Distinct().Select(item => (item, ValueOf(item))));
        _all = PriceFetchesViewModel.Ranked(items.Concat(runes).Distinct().Select(item => (item, ValueOf(item))));
        _items = PriceFetchesViewModel.Ranked(items.Select(item => (item, ValueOf(item))));

        var parts = new List<string>();

        if (unlisted.Count > 0)
            parts.Add(_localizer.Plural("ExoUnlisted", unlisted.Count));

        if (oldListings.Count > 0)
            parts.Add(_localizer.Plural("ExoListingsOld", oldListings.Count));

        if (PriceIssues.Say(_localizer, missingRunes.Count, oldRunes.Count, unknownSales.Count) is { Length: > 0 } issues)
            parts.Add(issues);

        Issues = string.Join(" · ", parts);
    }

    private void Changed()
    {
        var filter = Filter;

        _defaults.Chance = filter.Chance;
        _defaults.MinimumRoll = filter.MinimumRoll;
        _changed?.Invoke(filter);
        Refresh(_character);
    }

    private void ChooseType(CraftChoiceViewModel choice)
    {
        Toggle(_types, choice);
    }

    private void ChooseStat(CraftChoiceViewModel choice)
    {
        Toggle(_stats, choice);
    }

    private void Toggle(HashSet<int> chosen, CraftChoiceViewModel choice)
    {
        if (choice.Ids.Count == 0)
            chosen.Clear();
        else if (choice.Ids.All(chosen.Contains))
            chosen.ExceptWith(choice.Ids);
        else
            chosen.UnionWith(choice.Ids);

        MarkChoices();
        Changed();
    }

    [RelayCommand]
    private void SortBy(ExoSort sort)
    {
        // The same column again turns the order; another starts as a reader expects: the most first, names from A.
        IsAscending = Sort == sort ? !IsAscending : sort is ExoSort.Name or ExoSort.Type or ExoSort.Stat;
        Sort = sort;
        Changed();
    }

    partial void OnMinLevelTextChanged(string value)
    {
        Changed();
    }

    partial void OnMaxLevelTextChanged(string value)
    {
        Changed();
    }

    partial void OnMinimumRollTextChanged(string value)
    {
        Changed();
    }

    partial void OnChanceTextChanged(string value)
    {
        Changed();
    }

    partial void OnSearchChanged(string value)
    {
        Changed();
    }

    // An item a smith forges, named in the language, with its lines and the exos it can take.
    private sealed record Entry(int ItemId, string Name, int Level, int TypeId, string TypeName, IReadOnlyList<NaturalRange> Ranges, int[] Exos);

    // A row's figures, unknown as null.
    private sealed record Line(Entry Entry, ExoStat Stat, string StatName, ExoQuote Quote, DateTimeOffset SeenAt, long? SoldMonth);
}
