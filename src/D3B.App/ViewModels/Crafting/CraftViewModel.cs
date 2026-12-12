using System.Collections.ObjectModel;
using System.Globalization;
using Avalonia;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using D3B.App.Localization;
using D3B.App.ViewModels.Market;
using D3B.Bot.Crafting;
using D3B.Bot.Localization;
using D3B.Data.Recipes;

namespace D3B.App.ViewModels.Crafting;

/// <summary>The craft page, a tab of the editor: an item's recipe as a tree, the cheaper of buying and crafting each ingredient, what the craft costs and earns, and what to buy (D625); or every craft the filters keep, ranked (D629); or every exo and overmage of the equipment, ranked by margin (D632).</summary>
/// <remarks>
/// <para>
/// Each ingredient is bought in whole lots of exactly its quantity, the largest lots first (<see cref="ExactLots"/>), or
/// crafted from its own recipe when that costs less (<see cref="CraftPlanner"/>); the player may have one always bought. The
/// item's own price on the marketplace gives the profit and the return.
/// </para>
/// <para>
/// Read with the window's refresh while its tab shows; the tree is made again only when the prices, the item, the quantity,
/// the choices or the language changed, so that a fold and a scroll stay.
/// </para>
/// </remarks>
internal sealed partial class CraftViewModel : ObservableObject
{
    private const int ResultsShown = 60;

    // Each level of the tree indents its rows by this much.
    private const int IndentStep = 20;

    private readonly Localizer _localizer;
    private readonly HashSet<int> _alwaysBought = [];
    private readonly HashSet<string> _folded = [];
    private readonly HashSet<string> _unfolded = [];
    private ProfitSources? _sources;
    private RecipeCatalog? _recipes;
    private GameIcons? _icons;
    private GameTextFormatter? _says;
    private List<(int ItemId, string Name, string Detail)> _named = [];
    private CultureInfo? _namedCulture;
    private string _signature = "";

    /// <summary>Gets the app's texts.</summary>
    public Localizer Localizer => _localizer;

    /// <summary>Gets the client's kamas glyph, which the figures stand beside.</summary>
    [ObservableProperty]
    public partial Avalonia.Media.IImage? KamasGlyph { get; private set; }

    /// <summary>Gets the items with a recipe the search finds.</summary>
    public ObservableCollection<CraftItemViewModel> Results { get; } = [];

    /// <summary>Gets the characters whose bags and trips the page may use.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<ProfitCharacterViewModel> Characters { get; private set; } = [];

    /// <summary>Gets the character chosen.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CharacterName))]
    public partial ProfitCharacterViewModel? Character { get; private set; }

    /// <summary>Gets or sets what the search looks for.</summary>
    [ObservableProperty]
    public partial string Search { get; set; } = "";

    /// <summary>Gets or sets how many of the item to craft, as typed.</summary>
    [ObservableProperty]
    public partial string QuantityText { get; set; } = "1";

    /// <summary>Gets the item whose craft shows.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasItem), nameof(ShowsChoose))]
    public partial CraftItemViewModel? Item { get; private set; }

    /// <summary>Gets the craft's ingredients, a row each, indented by depth.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<CraftRowViewModel> Rows { get; private set; } = [];

    /// <summary>Gets what the item's recipe needs, its profession and level, said.</summary>
    [ObservableProperty]
    public partial string RecipeText { get; private set; } = "";

    /// <summary>Gets what the craft costs, said.</summary>
    [ObservableProperty]
    public partial string Total { get; private set; } = "";

    /// <summary>Gets what the total leaves out, said: the ingredients without a price.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsIncomplete))]
    public partial string TotalNote { get; private set; } = "";

    /// <summary>Gets the item's own price on the marketplace for the quantity, said.</summary>
    [ObservableProperty]
    public partial string Sell { get; private set; } = "";

    /// <summary>Gets how old the item's own price is, said.</summary>
    [ObservableProperty]
    public partial string SellAge { get; private set; } = "";

    /// <summary>Gets what the craft earns over its cost at the item's price, said.</summary>
    [ObservableProperty]
    public partial string Profit { get; private set; } = "";

    /// <summary>Gets the profit over the cost, in percent, said.</summary>
    [ObservableProperty]
    public partial string Roi { get; private set; } = "";

    /// <summary>Gets whether the craft earns more than it costs.</summary>
    [ObservableProperty]
    public partial bool IsProfitable { get; private set; }

    /// <summary>Gets whether the craft costs more than it earns.</summary>
    [ObservableProperty]
    public partial bool IsLoss { get; private set; }

    /// <summary>Gets the items to buy against the character's bags.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<ShoppingRowViewModel> Shopping { get; private set; } = [];

    /// <summary>Gets what buying what the bags lack costs, said.</summary>
    [ObservableProperty]
    public partial string ToBuyTotal { get; private set; } = "";

    /// <summary>Gets the items without a price, or with an old one.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasIssues))]
    public partial IReadOnlyList<PriceIssueViewModel> Issues { get; private set; } = [];

    /// <summary>Gets the issues counted, said.</summary>
    [ObservableProperty]
    public partial string IssuesText { get; private set; } = "";

    /// <summary>Gets whether a lot price is only the cheapest one known: the costs are estimates.</summary>
    [ObservableProperty]
    public partial bool HasEstimates { get; private set; }

    /// <summary>Gets the price trips the page offers: what is missing or old, every item of the recipe again, every item's sales history (D628).</summary>
    public PriceFetchesViewModel Fetches { get; }

    /// <summary>Gets every craft the filters keep, the page's other tab (D629).</summary>
    public CraftBatchViewModel Batch { get; }

    /// <summary>Gets every exo and overmage of the equipment the filters keep, the page's third tab (D632).</summary>
    public ExoRankingViewModel Exos { get; }

    /// <summary>Gets what breaking each item brings, the page's fourth tab (D686).</summary>
    public BrisageViewModel Brisage { get; }

    /// <summary>Gets the tab shown: one item's craft, the batch, the exos, or the brisage.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsItem), nameof(ShowsBatch), nameof(ShowsExos), nameof(ShowsBrisage))]
    public partial CraftTab Tab { get; private set; }

    /// <summary>Gets whether the pack holds the recipes, else why the page shows nothing.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsChoose))]
    public partial bool IsAvailable { get; private set; }

    /// <summary>Gets what the page says while it cannot show anything.</summary>
    [ObservableProperty]
    public partial string Unavailable { get; private set; } = "";

    /// <summary>Gets how many items with a recipe the search finds, said.</summary>
    [ObservableProperty]
    public partial string ResultsText { get; private set; } = "";

    /// <summary>Gets whether the page shows one item's craft.</summary>
    public bool ShowsItem => Tab is CraftTab.Item;

    /// <summary>Gets whether it shows the batch.</summary>
    public bool ShowsBatch => Tab is CraftTab.Batch;

    /// <summary>Gets whether it shows the exos.</summary>
    public bool ShowsExos => Tab is CraftTab.Exo;

    /// <summary>Gets whether it shows the brisage.</summary>
    public bool ShowsBrisage => Tab is CraftTab.Brisage;

    /// <summary>Gets whether an item is chosen.</summary>
    public bool HasItem => Item is not null;

    /// <summary>Gets whether the page asks for an item.</summary>
    public bool ShowsChoose => IsAvailable && Item is null;

    /// <summary>Gets whether the total leaves something out.</summary>
    public bool IsIncomplete => TotalNote.Length > 0;

    /// <summary>Gets whether an item lacks a price or has an old one.</summary>
    public bool HasIssues => Issues.Count > 0;

    /// <summary>Gets the character chosen's name, or the page's word for none.</summary>
    public string CharacterName => Character?.Name ?? _localizer["CraftNoCharacter"];

    /// <summary>Initializes a new instance of the <see cref="CraftViewModel"/> class.</summary>
    /// <param name="localizer">The app's texts.</param>
    /// <param name="toasts">What the app says briefly, if it says.</param>
    /// <param name="batchFilter">The batch's filters and sort remembered, or <see langword="null"/> for the defaults.</param>
    /// <param name="batchFilterChanged">Remembers them each time they change, if the app remembers them.</param>
    /// <param name="exoDefaults">The chance and roll an exo's profit is reckoned with, which the smithmagic workspace reads too, or <see langword="null"/> for the page's own.</param>
    /// <param name="exoFilter">The exos' filters and sort remembered, or <see langword="null"/> for the defaults.</param>
    /// <param name="exoFilterChanged">Remembers them each time they change, if the app remembers them.</param>
    /// <param name="brisage">The brisage's filters remembered, how they are remembered, the clipboard and where the DoFocus session is kept, or <see langword="null"/> for none.</param>
    public CraftViewModel(Localizer localizer, Toasts? toasts = null, CraftBatchFilter? batchFilter = null, Action<CraftBatchFilter>? batchFilterChanged = null, ExoDefaults? exoDefaults = null, ExoFilter? exoFilter = null, Action<ExoFilter>? exoFilterChanged = null, BrisageOptions? brisage = null)
    {
        _localizer = localizer;
        Fetches = new PriceFetchesViewModel(localizer, toasts, () =>
        {
            _signature = "";
            Plan();
        });
        Batch = new CraftBatchViewModel(localizer, toasts, Open, batchFilter, batchFilterChanged);
        Exos = new ExoRankingViewModel(localizer, toasts, OpenCraft, exoDefaults ?? new ExoDefaults(), exoFilter, exoFilterChanged);
        Brisage = new BrisageViewModel(localizer, toasts, OpenCraft, brisage?.Filter, brisage?.Changed, brisage?.Copy, brisage?.Tokens, brisage?.Http);
    }

    /// <summary>Reads the host again, the first time its sources.</summary>
    /// <param name="services">The host's services while it runs, else <see langword="null"/>: what was shown stays.</param>
    public void Refresh(IServiceProvider? services)
    {
        if (_sources is null && services is not null && ProfitSources.Of(services) is { } sources)
            Use(sources);

        Update();
    }

    /// <summary>Reads its sources: the host's, or a test's.</summary>
    /// <param name="sources">The sources.</param>
    public void Use(ProfitSources sources)
    {
        ArgumentNullException.ThrowIfNull(sources);

        _sources = sources;
        _recipes = sources.Recipes;
        _icons = GameIcons.Of(sources.Tables);
        KamasGlyph = _icons?.Glyph(D3B.Data.Icons.GameGlyph.Kamas);
        _signature = "";
        _namedCulture = null;
        Batch.Use(sources);
        Exos.Use(sources);
        Brisage.Use(sources);
        Update();
    }

    /// <summary>Shows an item's craft.</summary>
    /// <param name="itemId">The item, which has a recipe.</param>
    public void Show(int itemId)
    {
        if (_recipes?.Find(itemId) is null)
            return;

        Choose(new CraftItemViewModel(itemId, Says().Item(itemId), DetailOf(_recipes.Find(itemId)!), _icons?.Item(itemId), Choose));
    }

    /// <summary>Chooses the character whose bags and trips the page uses.</summary>
    /// <param name="key">The character.</param>
    public void ChooseCharacter(D3B.Bot.Characters.CharacterKey key)
    {
        if (Characters.FirstOrDefault(character => character.Key == key) is { } found)
            Choose(found);
    }

    private static string KeyOf(params object?[] parts)
    {
        return string.Join('|', parts);
    }

    private GameTextFormatter Says()
    {
        return _says ??= new GameTextFormatter(_localizer, _sources?.World, _sources?.Texts, _sources?.Tables);
    }

    private void Update()
    {
        if (_sources is null)
        {
            IsAvailable = false;
            Unavailable = _localizer["CraftWaiting"];

            return;
        }

        IsAvailable = _recipes is not null;
        Unavailable = _recipes is null ? _localizer["CraftNoRecipes"] : "";
        RefreshCharacters();

        if (_recipes is null)
            return;

        if (!_localizer.Culture.Equals(_namedCulture))
        {
            _says = null;
            _namedCulture = _localizer.Culture;
            _named = [.. _recipes.All.Select(recipe => (recipe.ResultId, Says().Item(recipe.ResultId), DetailOf(recipe))).OrderBy(item => item.Item2, StringComparer.Create(_localizer.Culture, true))];
            RefreshResults();

            if (Item is { } shown)
                Show(shown.ItemId);
        }

        // The tabs hidden wait: the batch costs every craft its filters keep, the exos every exo of theirs.
        if (Tab is CraftTab.Batch)
            Batch.Refresh(Character);
        else if (Tab is CraftTab.Exo)
            Exos.Refresh(Character);
        else if (Tab is CraftTab.Brisage)
            Brisage.Refresh(Character);
        else
            Plan();
    }

    private void RefreshCharacters()
    {
        var characters = ProfitCharacters.Of(_localizer, _sources!, Choose);
        var wanted = Character?.Key ?? characters.FirstOrDefault(character => character.IsOnline)?.Key;

        if (characters.Select(character => (character.Key, character.Detail)).SequenceEqual(Characters.Select(character => (character.Key, character.Detail))))
            return;

        foreach (var character in characters)
            character.IsSelected = character.Key == wanted;

        Characters = characters;
        Character = characters.FirstOrDefault(character => character.IsSelected);
        _signature = "";
    }

    private void Choose(ProfitCharacterViewModel character)
    {
        foreach (var each in Characters)
            each.IsSelected = each == character;

        Character = character;
        _signature = "";
        Update();
    }

    private void Choose(CraftItemViewModel item)
    {
        foreach (var result in Results)
            result.IsSelected = result.ItemId == item.ItemId;

        item.IsSelected = true;
        Item = item;
        _folded.Clear();
        _unfolded.Clear();
        _signature = "";
        Plan();
    }

    private string DetailOf(Recipe recipe)
    {
        return _localizer.Format("CraftRecipeDetail", Says().Name(GameTextValue.Job(recipe.JobId)), recipe.Level);
    }

    private void RefreshResults()
    {
        var search = Search.Trim();
        var found = search.Length == 0 ? _named : _named.Where(item => item.Name.Contains(search, StringComparison.CurrentCultureIgnoreCase)).ToList();

        Results.Clear();

        foreach (var (itemId, name, detail) in found.Take(ResultsShown))
            Results.Add(new CraftItemViewModel(itemId, name, detail, _icons?.Item(itemId), Choose) { IsSelected = Item?.ItemId == itemId });

        ResultsText = found.Count > ResultsShown ? _localizer.Format("CraftResultsMore", ResultsShown, found.Count) : _localizer.Plural("CraftResults", found.Count);
    }

    private int Quantity()
    {
        return int.TryParse(QuantityText, NumberStyles.Integer, _localizer.Culture, out var quantity) ? Math.Clamp(quantity, 1, 100_000) : 1;
    }

    private void Plan()
    {
        if (_sources is null || _recipes is null || Item is not { } item)
            return;

        var prices = _sources.Prices;
        var quantity = Quantity();
        var plan = CraftPlanner.Plan(_recipes, item.ItemId, quantity, prices.LotsOf, _alwaysBought);
        var items = CraftPlanner.ItemsOf(plan);
        var bags = Bags();

        // Made again only when something it shows changed: a fold and a scroll stay between two reads.
        var signature = KeyOf(item.ItemId, quantity, _localizer.Culture, Character?.Key, string.Join(',', _alwaysBought.Order()), string.Join(',', _unfolded.Order()), string.Join(',', _folded.Order()),
            string.Join(',', items.Select(id => KeyOf(id, prices.SeenAt(id), prices.UnitOf(id), prices.AgeOf(_localizer, id), bags.GetValueOrDefault(id)))));

        RefreshFetch(plan, items);

        if (signature == _signature)
            return;

        _signature = signature;

        var recipe = plan.Recipe!;
        var rows = new List<CraftRowViewModel>();

        foreach (var ingredient in plan.Ingredients)
            AddRows(rows, ingredient, item.ItemId.ToString(CultureInfo.InvariantCulture), 0);

        Rows = rows;
        RecipeText = _localizer.Format("CraftRecipeOf", Says().Name(GameTextValue.Job(recipe.JobId)), recipe.Level, recipe.Ingredients.Count);
        RefreshTotals(plan, quantity);
        RefreshShopping(plan, bags);
        RefreshIssues(items);
        HasEstimates = items.Skip(1).Any(prices.IsEstimated);
    }

    private void AddRows(List<CraftRowViewModel> rows, CraftNode node, string parent, int depth)
    {
        var path = parent + "/" + node.ItemId.ToString(CultureInfo.InvariantCulture);
        var hasChildren = node.Ingredients.Length > 0;

        // A crafted ingredient shows what it is crafted of; a bought one keeps its recipe folded.
        var expanded = hasChildren && (_unfolded.Contains(path) || (node.Choice is CraftChoice.Craft && !_folded.Contains(path)));

        rows.Add(RowOf(node, path, depth, hasChildren, expanded));

        if (!expanded)
            return;

        foreach (var ingredient in node.Ingredients)
            AddRows(rows, ingredient, path, depth + 1);
    }

    private CraftRowViewModel RowOf(CraftNode node, string path, int depth, bool hasChildren, bool expanded)
    {
        var prices = _sources!.Prices;
        var unit = prices.UnitOf(node.ItemId);
        var culture = _localizer.Culture;

        return new CraftRowViewModel(Toggle, ToggleAlwaysBuy)
        {
            Path = path,
            ItemId = node.ItemId,
            Name = Says().Item(node.ItemId),
            Icon = _icons?.Item(node.ItemId),
            Indent = new Thickness(depth * IndentStep, 0, 0, 0),
            Quantity = _localizer.Format("CraftTimes", node.Quantity.ToString("N0", culture)),
            Unit = unit is { } known ? KamasText.Of(_localizer, known) : "—",
            Age = prices.AgeOf(_localizer, node.ItemId),
            IsStale = prices.IsStale(node.ItemId),
            IsEstimated = prices.IsEstimated(node.ItemId),
            Choice = node.Choice,
            ChoiceText = _localizer[node.IsAlwaysBought && node.Choice is CraftChoice.Buy ? "CraftChoiceAlwaysBuy" : "CraftChoice" + node.Choice],
            Cost = node.Cost is { } cost ? KamasText.Of(_localizer, cost) : node.KnownCost > 0 ? _localizer.Format("CraftAtLeast", KamasText.Of(_localizer, node.KnownCost)) : "—",
            Tip = TipOf(node),
            HasChildren = hasChildren,
            IsExpanded = expanded,
            CanAlwaysBuy = node.Recipe is not null,
            IsAlwaysBought = node.IsAlwaysBought,
        };
    }

    private string TipOf(CraftNode node)
    {
        var lines = new List<string>();

        if (node.Purchase is { } purchase)
        {
            lines.Add(_localizer.Format("CraftLotsTip", LotsOf(purchase)));

            if (!purchase.IsComplete)
                lines.Add(_localizer.Format("CraftUncoveredTip", purchase.Uncovered));
        }
        else
        {
            lines.Add(_localizer["CraftNoPriceTip"]);
        }

        if (_sources!.Prices.IsEstimated(node.ItemId))
            lines.Add(_localizer["CraftEstimatedTip"]);

        if (node.Recipe is not null)
        {
            var buy = node.Purchase is { IsComplete: true } complete ? KamasText.Of(_localizer, complete.Cost) : "—";
            var craft = node.CraftCost is { } cost ? KamasText.Of(_localizer, cost) : "—";

            lines.Add(_localizer.Format("CraftBuyOrCraftTip", buy, craft));
        }

        return string.Join('\n', lines);
    }

    // « 7 × 10 + 1 × 1 = 7 120 K »: the player's own reckoning, the largest lots first.
    private string LotsOf(LotPlan plan)
    {
        var culture = _localizer.Culture;
        var parts = plan.Lots.Select(lot => _localizer.Format("CraftLotPart", lot.Count.ToString("N0", culture), lot.Size.ToString("N0", culture)));

        return plan.Lots.Length == 0 ? KamasText.Of(_localizer, 0) : $"{string.Join(" + ", parts)} = {KamasText.Of(_localizer, plan.Cost)}";
    }

    private void RefreshTotals(CraftNode plan, int quantity)
    {
        var missing = CraftPlanner.ShoppingList(plan).Count(line => !line.IsPriced);
        var sell = _sources!.Prices.UnitOf(plan.ItemId) is { } unit ? unit * quantity : (long?)null;

        Total = plan.IsComplete ? KamasText.Of(_localizer, plan.KnownCost) : _localizer.Format("CraftAtLeast", KamasText.Of(_localizer, plan.KnownCost));
        TotalNote = missing > 0 ? _localizer.Plural("CraftMissingNote", missing) : "";
        Sell = sell is { } value ? KamasText.Of(_localizer, value) : _localizer["CraftNoSellPrice"];
        SellAge = _sources.Prices.AgeOf(_localizer, plan.ItemId);

        if (sell is { } earned && plan.IsComplete)
        {
            var profit = earned - plan.KnownCost;

            Profit = (profit > 0 ? "+" : "") + KamasText.Of(_localizer, profit);
            Roi = plan.KnownCost > 0 ? _localizer.Format("CraftRoi", ((double)profit / plan.KnownCost).ToString("P0", _localizer.Culture)) : "";
            IsProfitable = profit > 0;
            IsLoss = profit < 0;
        }
        else
        {
            Profit = "—";
            Roi = _localizer[sell is null ? "CraftRoiNoSell" : "CraftRoiIncomplete"];
            IsProfitable = false;
            IsLoss = false;
        }
    }

    private void RefreshShopping(CraftNode plan, IReadOnlyDictionary<int, int> bags)
    {
        var culture = _localizer.Culture;
        var online = Character?.IsOnline == true;
        var rows = new List<ShoppingRowViewModel>();
        long total = 0;
        var complete = true;

        foreach (var line in CraftPlanner.ShoppingList(plan))
        {
            var have = online ? bags.GetValueOrDefault(line.ItemId) : 0;
            var toBuy = Math.Max(0, line.Quantity - have);
            var lots = toBuy > 0 && _sources!.Prices.LotsOf(line.ItemId) is { } sold ? ExactLots.Split(toBuy, sold) : null;
            var unpriced = toBuy > 0 && lots is not { IsComplete: true };

            if (lots is { IsComplete: true })
                total += lots.Cost;

            complete &= !unpriced;
            rows.Add(new ShoppingRowViewModel(
                _icons?.Item(line.ItemId),
                Says().Item(line.ItemId),
                line.Quantity.ToString("N0", culture),
                online ? have.ToString("N0", culture) : "—",
                toBuy.ToString("N0", culture),
                toBuy == 0 ? "" : lots is null ? _localizer["CraftNoPrice"] : LotsOf(lots),
                toBuy == 0 ? "" : lots is { IsComplete: true } ? KamasText.Of(_localizer, lots.Cost) : "—",
                toBuy == 0,
                unpriced));
        }

        Shopping = rows;
        ToBuyTotal = complete ? KamasText.Of(_localizer, total) : _localizer.Format("CraftAtLeast", KamasText.Of(_localizer, total));
    }

    private void RefreshIssues(IReadOnlyList<int> items)
    {
        var prices = _sources!.Prices;
        var issues = new List<PriceIssueViewModel>();

        foreach (var itemId in items)
        {
            if (prices.SeenAt(itemId) is null)
                issues.Add(new PriceIssueViewModel(itemId, _icons?.Item(itemId), Says().Item(itemId), _localizer["CraftNoPrice"], true));
            else if (prices.IsStale(itemId))
                issues.Add(new PriceIssueViewModel(itemId, _icons?.Item(itemId), Says().Item(itemId), prices.AgeOf(_localizer, itemId), false));
        }

        Issues = issues;
        IssuesText = PriceIssues.Say(_localizer, issues.Count(issue => issue.IsMissing), issues.Count(issue => !issue.IsMissing), 0);
    }

    private Dictionary<int, int> Bags()
    {
        if (Character is not { IsOnline: true } character || _sources?.Bots is not { } bots || !bots.TryGet(character.Key, out var bot))
            return [];

        return bot.State.Inventory.Values.Where(stack => !stack.IsWorn).GroupBy(stack => stack.ItemId).ToDictionary(stack => stack.Key, stack => stack.Sum(each => each.Quantity));
    }

    private void RefreshFetch(CraftNode plan, IReadOnlyList<int> items)
    {
        var prices = _sources!.Prices;
        var quantities = new Dictionary<int, long>();

        void Count(CraftNode node)
        {
            quantities[node.ItemId] = quantities.GetValueOrDefault(node.ItemId) + node.Quantity;

            foreach (var ingredient in node.Ingredients)
                Count(ingredient);
        }

        Count(plan);

        // An item's value is its price times how many of it the whole recipe tree holds, none without a price.
        var ranked = PriceFetchesViewModel.Ranked(items.Select(id => (id, prices.UnitOf(id) is { } unit ? (double?)unit * quantities.GetValueOrDefault(id) : null)));
        var needed = ranked.Where(id => prices.SeenAt(id) is null || prices.IsStale(id)).ToList();

        Fetches.Update(_sources.Trips, Character, needed, ranked, _localizer["CraftFetchNothing"], ranked, prices);
    }

    private void Open(int itemId)
    {
        Show(itemId);
        Tab = CraftTab.Item;
    }

    // An exo's item opens its craft only when it has a recipe.
    private void OpenCraft(int itemId)
    {
        if (_recipes?.Find(itemId) is not null)
            Open(itemId);
    }

    [RelayCommand]
    private void ShowTab(CraftTab tab)
    {
        Tab = tab;
        Update();
    }

    private void Toggle(CraftRowViewModel row)
    {
        if (row.IsExpanded)
        {
            _unfolded.Remove(row.Path);
            _folded.Add(row.Path);
        }
        else
        {
            _folded.Remove(row.Path);
            _unfolded.Add(row.Path);
        }

        Plan();
    }

    private void ToggleAlwaysBuy(CraftRowViewModel row)
    {
        if (!_alwaysBought.Remove(row.ItemId))
            _alwaysBought.Add(row.ItemId);

        Plan();
    }

    partial void OnSearchChanged(string value)
    {
        if (_recipes is not null)
            RefreshResults();
    }

    partial void OnQuantityTextChanged(string value)
    {
        Plan();
    }
}
