using System.Collections.Frozen;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using D3B.App.Localization;
using D3B.App.ViewModels.Market;
using D3B.Bot.Crafting;
using D3B.Bot.Localization;
using D3B.Bot.Market;
using D3B.Data.Recipes;

namespace D3B.App.ViewModels.Crafting;

/// <summary>The craft page's batch: every item with a recipe the filters keep, what one craft costs and earns, and how much of it the marketplace sells, sorted by any column (D602).</summary>
/// <remarks>
/// <para>
/// One craft of each item is costed as the item's own tab costs it (<see cref="CraftPlanner"/>), each ingredient bought in exact
/// lots or crafted, the cheaper way. A plan is made once an item and kept until a price is recorded: a filter or a sort made
/// again reads the plans kept, so that only the items no filter had kept yet are planned.
/// </para>
/// <para>
/// The profit is the item's price less the cost, no marketplace's tax taken off: D3B models none. A row whose cost lacks a
/// price, or whose item has none, goes after the others whichever way a figure it lacks is sorted.
/// </para>
/// </remarks>
internal sealed partial class CraftBatchViewModel : ObservableObject
{
    /// <summary>How many rows the batch shows at most, the first of the order chosen.</summary>
    public const int RowsShown = 150;

    private const int LevelCap = 200;

    // The equipment's types, measured on 3.7.14.18 (client.md, Smithmagic): amulets, rings, belts, boots, hats, cloaks, shields.
    private static readonly int[] _equipment = [1, 9, 10, 11, 16, 17, 82];

    // The weapons' types: bows, wands, staffs, daggers, swords, hammers, shovels, axes, scythes, lances.
    private static readonly int[] _weapons = [2, 3, 4, 5, 6, 7, 8, 19, 22, 271];

    private readonly Localizer _localizer;
    private readonly Action<int> _open;
    private readonly Action<CraftBatchFilter>? _changed;
    private readonly HashSet<int> _types;
    private readonly Dictionary<int, Plan> _plans = [];
    private ProfitSources? _sources;
    private RecipeCatalog? _recipes;
    private GameIcons? _icons;
    private GameTextFormatter? _says;
    private Entry[] _entries = [];
    private CultureInfo? _culture;
    private ProfitCharacterViewModel? _character;
    private int _plansVersion = -1;
    private int _historyVersion;
    private string _signature = "";
    private IReadOnlyList<int> _needed = [];
    private IReadOnlyList<int> _all = [];
    private IReadOnlyList<int> _crafted = [];

    // Kept apart from Job so that a profession remembered stays chosen until the pack names the professions.
    private int? _jobId;

    /// <summary>Gets the chips of the common types: every type, each equipment's, the weapons'.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<CraftChoiceViewModel> Chips { get; private set; } = [];

    /// <summary>Gets every type an item with a recipe has, by name.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<CraftChoiceViewModel> Types { get; private set; } = [];

    /// <summary>Gets the types kept, named, or the page's word for every one.</summary>
    [ObservableProperty]
    public partial string TypesText { get; private set; } = "";

    /// <summary>Gets the professions that craft, by name, every one first.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<CraftChoiceViewModel> Jobs { get; private set; } = [];

    /// <summary>Gets the profession chosen.</summary>
    [ObservableProperty]
    public partial CraftChoiceViewModel? Job { get; private set; }

    /// <summary>Gets or sets the lowest level kept, as typed.</summary>
    [ObservableProperty]
    public partial string MinLevelText { get; set; }

    /// <summary>Gets or sets the highest level kept, as typed.</summary>
    [ObservableProperty]
    public partial string MaxLevelText { get; set; }

    /// <summary>Gets or sets what the items' names contain.</summary>
    [ObservableProperty]
    public partial string Search { get; set; }

    /// <summary>Gets or sets whether only the items whose own price is known are kept.</summary>
    [ObservableProperty]
    public partial bool OnlyPriced { get; set; }

    /// <summary>Gets the column the rows are sorted by.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SortsByName), nameof(SortsByLevel), nameof(SortsByType), nameof(SortsByCost), nameof(SortsBySell), nameof(SortsByProfit), nameof(SortsByMargin))]
    [NotifyPropertyChangedFor(nameof(SortsBySoldDay), nameof(SortsBySoldWeek), nameof(SortsBySoldMonth), nameof(SortsByProfitPerDay))]
    public partial CraftBatchSort Sort { get; private set; }

    /// <summary>Gets whether the rows go from the least.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SortArrow))]
    public partial bool IsAscending { get; private set; }

    /// <summary>Gets the rows, the first <see cref="RowsShown"/> of the order chosen.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<CraftBatchRowViewModel> Rows { get; private set; } = [];

    /// <summary>Gets how many items the filters keep, said.</summary>
    [ObservableProperty]
    public partial string Summary { get; private set; } = "";

    /// <summary>Gets the prices missing or old and the histories missing among the items kept, said, or an empty text.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasIssues))]
    public partial string Issues { get; private set; } = "";

    /// <summary>Gets whether no item passes the filters.</summary>
    [ObservableProperty]
    public partial bool IsEmpty { get; private set; }

    /// <summary>Gets the price trips of the batch: its items and their ingredients, every one again, the items' histories (D601).</summary>
    public PriceFetchesViewModel Fetches { get; }

    /// <summary>Gets the filters and sort as they stand.</summary>
    public CraftBatchFilter Filter => new()
    {
        Types = [.. _types.Order()],
        MinLevel = Level(MinLevelText, 1),
        MaxLevel = Level(MaxLevelText, LevelCap),
        Job = _jobId,
        Search = Search.Trim(),
        OnlyPriced = OnlyPriced,
        Sort = Sort,
        Ascending = IsAscending,
    };

    /// <summary>Gets whether a price or a history is missing or old.</summary>
    public bool HasIssues => Issues.Length > 0;

    /// <summary>Gets the arrow beside the column sorted by.</summary>
    public string SortArrow => IsAscending ? "▲" : "▼";

    /// <summary>Gets whether the rows go by name.</summary>
    public bool SortsByName => Sort is CraftBatchSort.Name;

    /// <summary>Gets whether they go by level.</summary>
    public bool SortsByLevel => Sort is CraftBatchSort.Level;

    /// <summary>Gets whether they go by type.</summary>
    public bool SortsByType => Sort is CraftBatchSort.Type;

    /// <summary>Gets whether they go by cost.</summary>
    public bool SortsByCost => Sort is CraftBatchSort.Cost;

    /// <summary>Gets whether they go by the item's price.</summary>
    public bool SortsBySell => Sort is CraftBatchSort.Sell;

    /// <summary>Gets whether they go by profit.</summary>
    public bool SortsByProfit => Sort is CraftBatchSort.Profit;

    /// <summary>Gets whether they go by margin.</summary>
    public bool SortsByMargin => Sort is CraftBatchSort.Margin;

    /// <summary>Gets whether they go by the day's sales.</summary>
    public bool SortsBySoldDay => Sort is CraftBatchSort.SoldDay;

    /// <summary>Gets whether they go by the week's sales.</summary>
    public bool SortsBySoldWeek => Sort is CraftBatchSort.SoldWeek;

    /// <summary>Gets whether they go by the month's sales.</summary>
    public bool SortsBySoldMonth => Sort is CraftBatchSort.SoldMonth;

    /// <summary>Gets whether they go by profit a day.</summary>
    public bool SortsByProfitPerDay => Sort is CraftBatchSort.ProfitPerDay;

    /// <summary>Initializes a new instance of the <see cref="CraftBatchViewModel"/> class.</summary>
    /// <param name="localizer">The app's texts.</param>
    /// <param name="toasts">What the app says briefly, if it says.</param>
    /// <param name="open">Shows an item's craft on the page's other tab.</param>
    /// <param name="filter">The filters and sort remembered, or <see langword="null"/> for the defaults.</param>
    /// <param name="changed">Remembers the filters and sort each time they change, if the app remembers them.</param>
    public CraftBatchViewModel(Localizer localizer, Toasts? toasts, Action<int> open, CraftBatchFilter? filter = null, Action<CraftBatchFilter>? changed = null)
    {
        filter ??= new CraftBatchFilter();
        _localizer = localizer;
        _open = open;
        _types = [.. filter.Types];
        MinLevelText = filter.MinLevel.ToString(CultureInfo.InvariantCulture);
        MaxLevelText = filter.MaxLevel.ToString(CultureInfo.InvariantCulture);
        Search = filter.Search;
        OnlyPriced = filter.OnlyPriced;
        Sort = filter.Sort;
        IsAscending = filter.Ascending;
        _jobId = filter.Job;
        _changed = changed;
        Fetches = new PriceFetchesViewModel(localizer, toasts, () =>
        {
            _plansVersion = -1;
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
        _recipes = sources.Recipes;
        _icons = GameIcons.Of(sources.Tables);
        _culture = null;
        _plansVersion = -1;
        _signature = "";

        // Recorded on a relay's thread: the page reads the version on its own.
        if (sources.History is { } history)
            history.Changed += (_, _) => Interlocked.Increment(ref _historyVersion);
    }

    /// <summary>Makes the rows again when a filter, the sort, a price, a history or the language changed, and the trips in any case.</summary>
    /// <param name="character">The character whose trips fetch the prices, if one is chosen.</param>
    public void Refresh(ProfitCharacterViewModel? character)
    {
        _character = character;

        if (_sources is null || _recipes is null)
            return;

        if (!_localizer.Culture.Equals(_culture))
            NameEntries();

        var prices = _sources.Prices;
        var filter = Filter;
        var signature = string.Join('|', string.Join(',', filter.Types), filter.MinLevel, filter.MaxLevel, filter.Job, filter.Search, filter.OnlyPriced, filter.Sort, filter.Ascending,
            _localizer.Culture.Name, prices.Version, Volatile.Read(ref _historyVersion), prices.Now.Ticks / TimeSpan.TicksPerHour);

        if (signature != _signature)
        {
            _signature = signature;
            Rank(filter);
        }

        Fetches.Update(_sources.Trips, character, _needed, _all, _localizer["CraftFetchNothing"], _crafted);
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

    // The items with a recipe, named in the language, with the menus of their types and professions.
    private void NameEntries()
    {
        _says = null;
        _culture = _localizer.Culture;

        var says = Says();
        var items = _sources!.Tables.Items;
        var typeNames = new Dictionary<int, string>();

        _entries = [.. _recipes!.All.Select(recipe =>
        {
            var known = items.TryGetItem(recipe.ResultId, out var item);
            var type = known ? item.TypeId : -1;

            if (!typeNames.ContainsKey(type))
                typeNames[type] = type < 0 ? "—" : says.ItemType(type);

            return new Entry(recipe.ResultId, says.Item(recipe.ResultId), known ? item.Level : 0, type, typeNames[type], recipe.JobId);
        })];

        var names = StringComparer.Create(_localizer.Culture, true);
        var used = _entries.Select(entry => entry.TypeId).ToFrozenSet();
        var chips = new List<CraftChoiceViewModel> { new([], _localizer["CraftBatchEveryType"], ChooseType) };

        chips.AddRange(_equipment.Where(used.Contains).Select(type => new CraftChoiceViewModel([type], typeNames[type], ChooseType)));

        if (_weapons.Where(used.Contains).ToArray() is { Length: > 0 } weapons)
            chips.Add(new CraftChoiceViewModel(weapons, _localizer["CraftBatchWeapons"], ChooseType));

        Chips = chips;
        Types = [.. used.Where(type => type >= 0).Select(type => new CraftChoiceViewModel([type], typeNames[type], ChooseType)).OrderBy(choice => choice.Name, names)];

        var jobs = new List<CraftChoiceViewModel> { new([], _localizer["CraftBatchEveryJob"], ChooseJob) };

        jobs.AddRange(_entries.Select(entry => entry.JobId).Distinct().Select(job => new CraftChoiceViewModel([job], says.Name(GameTextValue.Job(job)), ChooseJob)).OrderBy(choice => choice.Name, names));
        Jobs = jobs;
        Job = jobs.FirstOrDefault(choice => choice.Ids.Count == 0 ? _jobId is null : choice.Ids[0] == _jobId) ?? jobs[0];
        MarkChoices();
    }

    private void MarkChoices()
    {
        foreach (var choice in Chips.Concat(Types))
            choice.IsSelected = choice.Ids.Count == 0 ? _types.Count == 0 : choice.Ids.All(_types.Contains);

        foreach (var choice in Jobs)
            choice.IsSelected = choice == Job;

        var named = Types.Where(choice => choice.IsSelected).Select(choice => choice.Name).ToList();

        TypesText = named.Count == 0 ? _localizer["CraftBatchEveryType"] : _localizer.Summary(named);
    }

    private void Rank(CraftBatchFilter filter)
    {
        var prices = _sources!.Prices;

        if (_plansVersion != prices.Version)
        {
            _plans.Clear();
            _plansVersion = prices.Version;
        }

        var kept = _entries.Where(entry => IsKept(entry, filter)).Select(entry => LineOf(entry, PlanOf(entry.ItemId))).ToList();

        kept.Sort(OrderOf(filter.Sort, filter.Ascending));
        Rows = [.. kept.Take(RowsShown).Select(RowOf)];
        IsEmpty = kept.Count == 0;
        Summary = kept.Count > RowsShown
            ? _localizer.Format("CraftBatchSummaryMore", RowsShown, kept.Count.ToString("N0", _localizer.Culture))
            : _localizer.Plural("CraftBatchSummary", kept.Count);
        RefreshFetchLists(kept);
    }

    private bool IsKept(Entry entry, CraftBatchFilter filter)
    {
        return (_types.Count == 0 || _types.Contains(entry.TypeId))
            && entry.Level >= filter.MinLevel && entry.Level <= filter.MaxLevel
            && (filter.Job is not { } job || entry.JobId == job)
            && (filter.Search.Length == 0 || entry.Name.Contains(filter.Search, StringComparison.CurrentCultureIgnoreCase))
            && (!filter.OnlyPriced || _sources!.Prices.UnitOf(entry.ItemId) is not null);
    }

    // One craft of the item, planned once until a price is recorded.
    private Plan PlanOf(int itemId)
    {
        if (_plans.TryGetValue(itemId, out var known))
            return known;

        var prices = _sources!.Prices;
        var root = CraftPlanner.Plan(_recipes!, itemId, 1, prices.LotsOf, FrozenSet<int>.Empty);
        var quantities = new Dictionary<int, long>();

        void Count(CraftNode node)
        {
            quantities[node.ItemId] = quantities.GetValueOrDefault(node.ItemId) + node.Quantity;

            foreach (var ingredient in node.Ingredients)
                Count(ingredient);
        }

        Count(root);

        var plan = new Plan(root.KnownCost, root.IsComplete, CraftPlanner.ShoppingList(root).Count(line => !line.IsPriced), prices.UnitOf(itemId), [.. quantities]);

        _plans[itemId] = plan;

        return plan;
    }

    private Line LineOf(Entry entry, Plan plan)
    {
        var history = _sources!.History?.Of(entry.ItemId);
        long? cost = plan.IsComplete ? plan.Cost : null;
        long? profit = cost is { } known && plan.Sell is { } sell ? sell - known : null;
        double? perDay = history?.SoldPerDay(ItemHistory.Month);

        return new Line(
            entry,
            plan,
            history,
            cost,
            profit,
            profit is { } earned && cost > 0 ? (double)earned / cost.Value : null,
            history?.SoldLastDay,
            history?.Sold(ItemHistory.Week),
            history?.Sold(ItemHistory.Month),
            profit is { } each && perDay is { } pace ? each * pace : null);
    }

    private Comparison<Line> OrderOf(CraftBatchSort sort, bool ascending)
    {
        var names = StringComparer.Create(_localizer.Culture, true);

        int By(Line a, Line b)
        {
            return sort switch
            {
                CraftBatchSort.Name => ascending ? names.Compare(a.Entry.Name, b.Entry.Name) : names.Compare(b.Entry.Name, a.Entry.Name),
                CraftBatchSort.Level => ascending ? a.Entry.Level.CompareTo(b.Entry.Level) : b.Entry.Level.CompareTo(a.Entry.Level),
                CraftBatchSort.Type => ascending ? names.Compare(a.Entry.TypeName, b.Entry.TypeName) : names.Compare(b.Entry.TypeName, a.Entry.TypeName),
                CraftBatchSort.Cost => Compare(a.Cost, b.Cost, ascending),
                CraftBatchSort.Sell => Compare(a.Plan.Sell, b.Plan.Sell, ascending),
                CraftBatchSort.Margin => Compare(a.Margin, b.Margin, ascending),
                CraftBatchSort.SoldDay => Compare(a.SoldDay, b.SoldDay, ascending),
                CraftBatchSort.SoldWeek => Compare(a.SoldWeek, b.SoldWeek, ascending),
                CraftBatchSort.SoldMonth => Compare(a.SoldMonth, b.SoldMonth, ascending),
                CraftBatchSort.ProfitPerDay => Compare(a.ProfitPerDay, b.ProfitPerDay, ascending),
                _ => Compare(a.Profit, b.Profit, ascending),
            };
        }

        // A row whose cost lacks a price or whose item has none goes last, whatever the column; then by name, then by item.
        return (a, b) =>
        {
            var complete = a.IsComplete.CompareTo(b.IsComplete);

            if (complete != 0)
                return -complete;

            var by = By(a, b);

            if (by != 0)
                return by;

            var name = names.Compare(a.Entry.Name, b.Entry.Name);

            return name != 0 ? name : a.Entry.ItemId.CompareTo(b.Entry.ItemId);
        };
    }

    private CraftBatchRowViewModel RowOf(Line line)
    {
        var culture = _localizer.Culture;
        var prices = _sources!.Prices;
        var itemId = line.Entry.ItemId;
        var none = "—";

        string Sold(long? count)
        {
            return count is { } sold ? sold.ToString("N0", culture) : none;
        }

        var tips = new List<string>
        {
            line.Entry.Name,
            prices.SeenAt(itemId) is null ? _localizer["CraftNoSellPrice"] : _localizer.Format("CraftBatchSellTip", prices.AgeOf(_localizer, itemId)),
            line.History is { } history ? _localizer.Format("CraftBatchHistoryTip", Ago.Of(_localizer, "PriceSeen", history.SeenAt, prices.Now)) : _localizer["FarmingVolumeUnknown"],
        };

        if (line.Plan.Missing > 0)
            tips.Add(_localizer.Plural("CraftMissingNote", line.Plan.Missing));

        tips.Add(_localizer["CraftBatchOpenTip"]);

        return new CraftBatchRowViewModel(_open)
        {
            ItemId = itemId,
            Name = line.Entry.Name,
            Icon = _icons?.Item(itemId),
            Level = line.Entry.Level.ToString(culture),
            Type = line.Entry.TypeName,
            Cost = line.Cost is { } cost ? KamasText.Of(_localizer, cost) : _localizer.Format("CraftAtLeast", KamasText.Of(_localizer, line.Plan.Cost)),
            Missing = line.Plan.Missing > 0 ? _localizer.Plural("CraftBatchMissing", line.Plan.Missing) : "",
            Sell = line.Plan.Sell is { } sell ? KamasText.Of(_localizer, sell) : none,
            Profit = line.Profit is { } profit ? (profit > 0 ? "+" : "") + KamasText.Of(_localizer, profit) : none,
            Margin = line.Margin is { } margin ? margin.ToString("P0", culture) : none,
            SoldDay = Sold(line.SoldDay),
            SoldWeek = Sold(line.SoldWeek),
            SoldMonth = Sold(line.SoldMonth),
            ProfitPerDay = line.ProfitPerDay is { } perDay ? (perDay > 0 ? "+" : "") + KamasText.Of(_localizer, perDay) : none,
            Tip = string.Join('\n', tips),
            IsUnpriced = line.Plan.Sell is null,
            IsUnknownSales = line.History is null,
            IsProfitable = line.Profit > 0,
            IsLoss = line.Profit < 0,
        };
    }

    // The trips' lists (D601): the items kept and their ingredients for the prices, the items alone for the histories.
    private void RefreshFetchLists(List<Line> kept)
    {
        var prices = _sources!.Prices;
        var quantities = new Dictionary<int, long>();

        foreach (var line in kept)
        {
            foreach (var (itemId, quantity) in line.Plan.Items)
                quantities[itemId] = quantities.GetValueOrDefault(itemId) + quantity;
        }

        // An item's value is its price times how many of it one craft of each item kept takes, none without a price.
        double? ValueOf(int itemId)
        {
            return prices.UnitOf(itemId) is { } unit ? (double)unit * quantities[itemId] : null;
        }

        var crafted = kept.Select(line => line.Entry.ItemId).ToList();
        var missing = quantities.Keys.Where(item => prices.SeenAt(item) is null).ToList();
        var old = quantities.Keys.Where(prices.IsStale).ToList();
        var unknownSales = _sources.History is not null ? kept.Where(line => line.History is null).Select(line => line.Entry.ItemId).ToList() : [];

        // A trip reads each item's history right after its price (D600): an item lacking only its history is fetched too.
        _needed = PriceFetchesViewModel.Ranked(missing.Concat(old).Concat(unknownSales).Distinct().Select(item => (item, ValueOf(item))));
        _all = PriceFetchesViewModel.Ranked(quantities.Keys.Select(item => (item, ValueOf(item))));
        _crafted = PriceFetchesViewModel.Ranked(crafted.Select(item => (item, ValueOf(item))));
        Issues = PriceIssues.Say(_localizer, missing.Count, old.Count, unknownSales.Count);
    }

    private void Changed()
    {
        _changed?.Invoke(Filter);
        Refresh(_character);
    }

    private void ChooseType(CraftChoiceViewModel choice)
    {
        if (choice.Ids.Count == 0)
            _types.Clear();
        else if (choice.Ids.All(_types.Contains))
            _types.ExceptWith(choice.Ids);
        else
            _types.UnionWith(choice.Ids);

        MarkChoices();
        Changed();
    }

    private void ChooseJob(CraftChoiceViewModel choice)
    {
        Job = choice;
        _jobId = choice.Ids.Count == 0 ? null : choice.Ids[0];
        MarkChoices();
        Changed();
    }

    [RelayCommand]
    private void SortBy(CraftBatchSort sort)
    {
        // The same column again turns the order; another starts as a reader expects: the most first, names and types from A.
        IsAscending = Sort == sort ? !IsAscending : sort is CraftBatchSort.Name or CraftBatchSort.Type;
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

    partial void OnSearchChanged(string value)
    {
        Changed();
    }

    partial void OnOnlyPricedChanged(bool value)
    {
        Changed();
    }

    // An item with a recipe, named in the language.
    private readonly record struct Entry(int ItemId, string Name, int Level, int TypeId, string TypeName, int JobId);

    // One craft of an item: its cost at the prices known, whether they are all known, how many it lacks, the item's own
    // price, and every item of its tree with how many of it the craft takes.
    private sealed record Plan(long Cost, bool IsComplete, int Missing, long? Sell, KeyValuePair<int, long>[] Items);

    // An item kept and its figures, unknown as null.
    private sealed record Line(Entry Entry, Plan Plan, ItemHistory? History, long? Cost, long? Profit, double? Margin, long? SoldDay, long? SoldWeek, long? SoldMonth, double? ProfitPerDay)
    {
        public bool IsComplete => Cost is not null && Plan.Sell is not null;
    }
}
