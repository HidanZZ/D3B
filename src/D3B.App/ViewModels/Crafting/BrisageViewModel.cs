using System.Collections.Frozen;
using System.Collections.Immutable;
using System.Globalization;
using System.Net;
using System.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using D3B.App.Controls;
using D3B.App.Hosting;
using D3B.App.Localization;
using D3B.App.ViewModels.Market;
using D3B.Bot.Brisage;
using D3B.Bot.Crafting;
using D3B.Bot.Smithmagic;
using D3B.Data.Recipes;
using D3B.Engine.Brisage;

namespace D3B.App.ViewModels.Crafting;

/// <summary>The craft page's brisage: every item with a recipe whose lines give runes, what breaking it brings without focus and focused on each line, what getting it costs, the profit, the return and the break-even coefficient, sorted by any column (D686).</summary>
/// <remarks>
/// <para>
/// The maths are the earlier tool's, ported to <see cref="Brisage"/>. The items' lines are the pack's, read as the smithmagic
/// pages read them; the coefficients are the player's, by server, imported from a HAR file or fetched from DoFocus with his
/// own session, never guessed: an item without one says so. The runes' prices are the marketplace's, or the player's own.
/// </para>
/// <para>
/// The cost is the cheaper of crafting the item, planned as the batch plans it (<see cref="CraftPlanner"/>), and buying it.
/// </para>
/// </remarks>
internal sealed partial class BrisageViewModel : ObservableObject
{
    /// <summary>How many rows the brisage shows at most, the first of the order chosen.</summary>
    public const int RowsShown = 150;

    /// <summary>How many items each top lists.</summary>
    public const int TopCount = 5;

    private const int LevelCap = 200;

    // The equipment's types, as the batch's chips (D629).
    private static readonly int[] _equipment = [1, 9, 10, 11, 16, 17, 82];

    // The weapons' types, as the batch's chips (D629).
    private static readonly int[] _weapons = [2, 3, 4, 5, 6, 7, 8, 19, 22, 271];

    private static readonly TimeSpan _oldCoefficient = TimeSpan.FromDays(7);

    private readonly Localizer _localizer;
    private readonly Toasts? _toasts;
    private readonly Action<int> _openCraft;
    private readonly Action<string>? _copy;
    private readonly Action<BrisageFilter>? _changed;
    private readonly DofocusTokenStore? _tokens;
    private readonly HttpMessageInvoker? _http;
    private readonly HashSet<int> _types;
    private readonly Dictionary<int, long> _overrides;
    private readonly Dictionary<(int ItemId, int Line), int> _jets = [];
    private readonly Dictionary<int, Plan> _plans = [];
    private ProfitSources? _sources;
    private RecipeCatalog? _recipes;
    private GameIcons? _icons;
    private GameTextFormatter? _says;
    private Candidate[] _candidates = [];
    private CultureInfo? _culture;
    private ProfitCharacterViewModel? _character;
    private int _plansVersion = -1;
    private int _jetsVersion;
    private string _signature = "";
    private List<Outcome> _kept = [];
    private int? _selected;
    private int _detailFor = -1;
    private CancellationTokenSource? _fetch;
    private HttpClient? _client;
    private DateTimeOffset? _tokenSince;
    private IReadOnlyList<int> _needed = [];
    private IReadOnlyList<int> _all = [];
    private IReadOnlyList<int> _crafted = [];

    /// <summary>Gets the chips of the common types: every type, each equipment's, the weapons'.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<CraftChoiceViewModel> Chips { get; private set; } = [];

    /// <summary>Gets or sets the lowest level kept, as typed.</summary>
    [ObservableProperty]
    public partial string MinLevelText { get; set; }

    /// <summary>Gets or sets the highest level kept, as typed.</summary>
    [ObservableProperty]
    public partial string MaxLevelText { get; set; }

    /// <summary>Gets or sets what the items' names contain.</summary>
    [ObservableProperty]
    public partial string Search { get; set; }

    /// <summary>Gets or sets the least profit kept, as typed, empty for any.</summary>
    [ObservableProperty]
    public partial string MinProfitText { get; set; }

    /// <summary>Gets or sets the least return kept, in percent, as typed, empty for any.</summary>
    [ObservableProperty]
    public partial string MinRoiText { get; set; }

    /// <summary>Gets or sets the highest break-even coefficient kept, in percent, as typed.</summary>
    [ObservableProperty]
    public partial string MaxBreakEvenText { get; set; }

    /// <summary>Gets or sets whether only the items that earn are kept.</summary>
    [ObservableProperty]
    public partial bool OnlyProfitable { get; set; }

    /// <summary>Gets or sets the game server whose coefficients are read and fetched, as typed, empty for the last one imported.</summary>
    [ObservableProperty]
    public partial string ServerText { get; set; }

    /// <summary>Gets the servers coefficients were kept for, the last imported first.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<string> Servers { get; private set; } = [];

    /// <summary>Gets the server read: the one typed, else the last imported, else an empty text.</summary>
    [ObservableProperty]
    public partial string Server { get; private set; } = "";

    /// <summary>Gets which roll the lines are read with.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(JetIsLow), nameof(JetIsMiddle), nameof(JetIsHigh))]
    public partial BrisageJet Jet { get; private set; }

    /// <summary>Gets how the runes are counted.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(RoundsDefault), nameof(RoundsFloor), nameof(RoundsCeil))]
    public partial RuneRounding Rounding { get; private set; }

    /// <summary>Gets the column the rows are sorted by.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SortsByName), nameof(SortsByLevel), nameof(SortsByType), nameof(SortsByCoefficient), nameof(SortsByRevenue), nameof(SortsByCost), nameof(SortsByProfit), nameof(SortsByRoi), nameof(SortsByBreakEven))]
    public partial BrisageSort Sort { get; private set; }

    /// <summary>Gets whether the rows go from the least.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SortArrow))]
    public partial bool IsAscending { get; private set; }

    /// <summary>Gets the rows, the first <see cref="RowsShown"/> of the order chosen.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<BrisageRowViewModel> Rows { get; private set; } = [];

    /// <summary>Gets the items that earn the most, kept by the filters.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<BrisageRankViewModel> TopProfit { get; private set; } = [];

    /// <summary>Gets the items of the best return, kept by the filters.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<BrisageRankViewModel> TopRoi { get; private set; } = [];

    /// <summary>Gets how many items the filters keep and how many lack a coefficient, said.</summary>
    [ObservableProperty]
    public partial string Summary { get; private set; } = "";

    /// <summary>Gets the runes' prices missing or old, said, or an empty text.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasIssues))]
    public partial string Issues { get; private set; } = "";

    /// <summary>Gets what the page says while no row shows, or an empty text.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsEmpty))]
    public partial string EmptyText { get; private set; } = "";

    /// <summary>Gets what the page says while no coefficient is kept for the server, or an empty text.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasCoefficientNote))]
    public partial string CoefficientNote { get; private set; } = "";

    /// <summary>Gets the item the detail shows, named, or an empty text.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasDetail))]
    public partial string DetailName { get; private set; } = "";

    /// <summary>Gets its level and type, said.</summary>
    [ObservableProperty]
    public partial string DetailHeader { get; private set; } = "";

    /// <summary>Gets its coefficient, its server and its age, said.</summary>
    [ObservableProperty]
    public partial string DetailCoefficient { get; private set; } = "";

    /// <summary>Gets its lines.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<BrisageLineViewModel> Lines { get; private set; } = [];

    /// <summary>Gets the best way to break it, said.</summary>
    [ObservableProperty]
    public partial string Strategy { get; private set; } = "";

    /// <summary>Gets the profit's steps, said one a line.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<string> Steps { get; private set; } = [];

    /// <summary>Gets what the last import or fetch did, said.</summary>
    [ObservableProperty]
    public partial string ImportStatus { get; private set; } = "";

    /// <summary>Gets whether the last import or fetch failed.</summary>
    [ObservableProperty]
    public partial bool IsImportError { get; private set; }

    /// <summary>Gets the DoFocus session the last HAR imported held, or the one kept from before; set by the tests directly.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasToken))]
    [NotifyPropertyChangedFor(nameof(TokenStatus))]
    public partial string TokenText { get; internal set; } = "";

    /// <summary>Gets whether DoFocus refused the session as expired.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TokenStatus))]
    public partial bool IsTokenExpired { get; private set; }

    /// <summary>Gets whether a fetch from DoFocus runs.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanFetch))]
    public partial bool IsFetching { get; private set; }

    /// <summary>Gets the filtered list's fetch, said with how many items it asks.</summary>
    [ObservableProperty]
    public partial string FetchFilteredText { get; private set; } = "";

    /// <summary>Gets the price trips of the brisage: the runes and the items kept, and their ingredients (D628).</summary>
    public PriceFetchesViewModel Fetches { get; }

    /// <summary>Gets the filters, reckoning and sort as they stand.</summary>
    public BrisageFilter Filter => new()
    {
        Types = [.. _types.Order()],
        MinLevel = Level(MinLevelText, 1),
        MaxLevel = Level(MaxLevelText, LevelCap),
        Search = Search.Trim(),
        MinProfit = long.TryParse(Digits(MinProfitText), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var profit) ? profit : null,
        MinRoi = double.TryParse(MinRoiText.Trim().TrimEnd('%'), NumberStyles.Float, _localizer.Culture, out var roi) ? roi : null,
        MaxBreakEven = double.TryParse(MaxBreakEvenText.Trim().TrimEnd('%'), NumberStyles.Float, _localizer.Culture, out var breakEven) && breakEven > 0 ? breakEven : Brisage.MaxBreakEvenCoefficient,
        OnlyProfitable = OnlyProfitable,
        Sort = Sort,
        Ascending = IsAscending,
        Server = ServerText.Trim() is { Length: > 0 } server ? server : null,
        Jet = Jet,
        Rounding = Rounding,
        RunePrices = new SortedDictionary<int, long>(_overrides),
    };

    /// <summary>Gets whether the detail shows an item.</summary>
    public bool HasDetail => DetailName.Length > 0;

    /// <summary>Gets whether no row shows.</summary>
    public bool IsEmpty => EmptyText.Length > 0;

    /// <summary>Gets whether a rune's price is missing or old.</summary>
    public bool HasIssues => Issues.Length > 0;

    /// <summary>Gets whether no coefficient is kept for the server.</summary>
    public bool HasCoefficientNote => CoefficientNote.Length > 0;

    /// <summary>Gets whether a session is kept.</summary>
    public bool HasToken => DofocusToken.CookieOf(TokenText) is not null;

    /// <summary>Gets the session's state, said: none, taken from a HAR on a date, or expired.</summary>
    public string TokenStatus => IsTokenExpired ? _localizer["BrisageTokenStatusExpired"]
        : HasToken ? _localizer.Format("BrisageTokenStatusFrom", _tokenSince?.ToLocalTime().ToString("g", _localizer.Culture) ?? "—")
        : _localizer["BrisageTokenStatusNone"];

    /// <summary>Gets whether a fetch may start.</summary>
    public bool CanFetch => !IsFetching;

    /// <summary>Gets how the session is kept, said: encrypted for the player's account, or plain.</summary>
    public string TokenNote => _localizer[DofocusTokenStore.IsProtected ? "BrisageTokenProtected" : "BrisageTokenPlain"];

    /// <summary>Gets the arrow beside the column sorted by.</summary>
    public string SortArrow => IsAscending ? "▲" : "▼";

    /// <summary>Gets whether the lines are read at their least.</summary>
    public bool JetIsLow => Jet is BrisageJet.Low;

    /// <summary>Gets whether they are read at their middle.</summary>
    public bool JetIsMiddle => Jet is BrisageJet.Middle;

    /// <summary>Gets whether they are read at their most.</summary>
    public bool JetIsHigh => Jet is BrisageJet.High;

    /// <summary>Gets whether the runes are counted as fractions.</summary>
    public bool RoundsDefault => Rounding is RuneRounding.Default;

    /// <summary>Gets whether they are rounded down.</summary>
    public bool RoundsFloor => Rounding is RuneRounding.Floor;

    /// <summary>Gets whether they are rounded up.</summary>
    public bool RoundsCeil => Rounding is RuneRounding.Ceil;

    /// <summary>Gets whether the rows go by name.</summary>
    public bool SortsByName => Sort is BrisageSort.Name;

    /// <summary>Gets whether they go by level.</summary>
    public bool SortsByLevel => Sort is BrisageSort.Level;

    /// <summary>Gets whether they go by type.</summary>
    public bool SortsByType => Sort is BrisageSort.Type;

    /// <summary>Gets whether they go by coefficient.</summary>
    public bool SortsByCoefficient => Sort is BrisageSort.Coefficient;

    /// <summary>Gets whether they go by revenue.</summary>
    public bool SortsByRevenue => Sort is BrisageSort.Revenue;

    /// <summary>Gets whether they go by cost.</summary>
    public bool SortsByCost => Sort is BrisageSort.Cost;

    /// <summary>Gets whether they go by profit.</summary>
    public bool SortsByProfit => Sort is BrisageSort.Profit;

    /// <summary>Gets whether they go by return.</summary>
    public bool SortsByRoi => Sort is BrisageSort.Roi;

    /// <summary>Gets whether they go by break-even coefficient.</summary>
    public bool SortsByBreakEven => Sort is BrisageSort.BreakEven;

    /// <summary>Initializes a new instance of the <see cref="BrisageViewModel"/> class.</summary>
    /// <param name="localizer">The app's texts.</param>
    /// <param name="toasts">What the app says briefly, if it says.</param>
    /// <param name="openCraft">Shows an item's craft on the page's first tab.</param>
    /// <param name="filter">The filters remembered, or <see langword="null"/> for the defaults.</param>
    /// <param name="changed">Remembers the filters each time they change, if the app remembers them.</param>
    /// <param name="copy">Copies a text to the clipboard, if the app can.</param>
    /// <param name="tokens">Where the DoFocus session is kept, if the app keeps it.</param>
    /// <param name="http">The client DoFocus is asked with, or <see langword="null"/> for the page's own.</param>
    public BrisageViewModel(Localizer localizer, Toasts? toasts, Action<int> openCraft, BrisageFilter? filter = null, Action<BrisageFilter>? changed = null, Action<string>? copy = null, DofocusTokenStore? tokens = null, HttpMessageInvoker? http = null)
    {
        ArgumentNullException.ThrowIfNull(localizer);

        filter ??= new BrisageFilter();
        _localizer = localizer;
        _toasts = toasts;
        _openCraft = openCraft;
        _copy = copy;
        _tokens = tokens;
        _http = http;
        _types = [.. filter.Types];
        _overrides = new Dictionary<int, long>(filter.RunePrices ?? new Dictionary<int, long>());
        MinLevelText = filter.MinLevel.ToString(CultureInfo.InvariantCulture);
        MaxLevelText = filter.MaxLevel.ToString(CultureInfo.InvariantCulture);
        Search = filter.Search ?? "";
        MinProfitText = filter.MinProfit?.ToString(CultureInfo.InvariantCulture) ?? "";
        MinRoiText = filter.MinRoi?.ToString(localizer.Culture) ?? "";
        MaxBreakEvenText = filter.MaxBreakEven.ToString(localizer.Culture);
        OnlyProfitable = filter.OnlyProfitable;
        ServerText = filter.Server ?? "";

        // A choice the app no longer has, remembered by an earlier version, gives the default back.
        var known = Enum.IsDefined(filter.Sort);

        Sort = known ? filter.Sort : BrisageSort.Profit;
        IsAscending = known && filter.Ascending;
        Jet = Enum.IsDefined(filter.Jet) ? filter.Jet : BrisageJet.Middle;
        Rounding = Enum.IsDefined(filter.Rounding) ? filter.Rounding : RuneRounding.Default;
        _tokenSince = tokens?.SavedAt();
        TokenText = tokens?.Load() ?? "";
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
        _detailFor = -1;
    }

    /// <summary>Makes the rows again when a filter, the sort, a price, a coefficient, a roll or the language changed, and the trips in any case.</summary>
    /// <param name="character">The character whose trips fetch the prices, if one is chosen.</param>
    public void Refresh(ProfitCharacterViewModel? character)
    {
        _character = character;

        if (_sources is null || _recipes is null)
            return;

        if (!_localizer.Culture.Equals(_culture))
        {
            NameCandidates();
            OnPropertyChanged(nameof(TokenNote));
            OnPropertyChanged(nameof(TokenStatus));
        }

        var prices = _sources.Prices;
        var coefficients = _sources.Coefficients;

        if (coefficients?.Servers is { } servers && !servers.SequenceEqual(Servers))
            Servers = servers;

        Server = ServerText.Trim() is { Length: > 0 } typed ? typed : Servers.Count > 0 ? Servers[0] : "";

        var filter = Filter;
        var signature = string.Join('|', string.Join(',', filter.Types), filter.MinLevel, filter.MaxLevel, filter.Search, filter.MinProfit, filter.MinRoi, filter.MaxBreakEven, filter.OnlyProfitable,
            filter.Sort, filter.Ascending, Server, filter.Jet, filter.Rounding, string.Join(',', _overrides), _jetsVersion, _selected, _localizer.Culture.Name, prices.Version,
            prices.Now.Ticks / TimeSpan.TicksPerHour, coefficients?.Version);

        if (signature != _signature)
        {
            _signature = signature;
            Rank(filter);
        }

        Fetches.Update(_sources.Trips, character, _needed, _all, _localizer["CraftFetchNothing"], _crafted, prices);
    }

    /// <summary>Shows an item in the detail.</summary>
    /// <param name="itemId">The item.</param>
    public void Select(int itemId)
    {
        _selected = itemId;
        Refresh(_character);
    }

    /// <summary>Imports the coefficients of a HAR file the player exported from his browser.</summary>
    /// <param name="content">The file's text, which is not kept.</param>
    /// <returns>A task that completes once they are kept.</returns>
    public async Task ImportHarAsync(string content)
    {
        ArgumentNullException.ThrowIfNull(content);

        await ImportAsync(new HarCoefficientSource(content), CancellationToken.None);
    }

    /// <summary>Imports the coefficients of a HAR file, read from its path.</summary>
    /// <param name="path">The file.</param>
    /// <returns>A task that completes once they are kept.</returns>
    public async Task ImportHarFileAsync(string path)
    {
        string content;

        try
        {
            content = await File.ReadAllTextAsync(path);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            Say(_localizer["BrisageImportUnreadable"], true);

            return;
        }

        await ImportHarAsync(content);
    }

    /// <summary>Gets every item the filters keep as CSV: its figures, unrounded, the columns named in the app's language.</summary>
    /// <returns>The text.</returns>
    public string Csv()
    {
        var culture = CultureInfo.InvariantCulture;
        var text = new StringBuilder();

        static string Cell(string value)
        {
            return value.IndexOfAny([';', '"', '\n', '\r']) >= 0 ? $"\"{value.Replace("\"", "\"\"", StringComparison.Ordinal)}\"" : value;
        }

        string Number(double? value)
        {
            return value?.ToString("0.####", culture) ?? "";
        }

        string[] heads = ["BrisageCsvItemId", "BrisageColumnItem", "BrisageColumnLevel", "BrisageColumnType", "BrisageServer", "BrisageColumnCoefficient", "BrisageCsvCoefficientDate",
            "BrisageCsvWithoutFocus", "BrisageColumnRevenue", "BrisageColumnStrategy", "BrisageCsvCraftCost", "BrisageCsvItemPrice", "BrisageCsvAcquisition", "BrisageColumnProfit",
            "BrisageColumnRoi", "BrisageColumnBreakEven", "BrisageCsvStatus"];

        text.AppendJoin(';', heads.Select(head => Cell(_localizer[head]))).Append("\r\n");

        foreach (var outcome in _kept)
        {
            var deal = outcome.Deal;

            text.AppendJoin(';',
            [
                outcome.Candidate.ItemId.ToString(culture),
                Cell(outcome.Candidate.Name),
                outcome.Candidate.Level.ToString(culture),
                Cell(outcome.Candidate.TypeName),
                Cell(outcome.Coefficient?.Server ?? Server),
                Number(outcome.Coefficient?.Value),
                outcome.Coefficient?.SourceDate.ToString("O", culture) ?? "",
                Number(outcome.Revenue?.TotalWithoutFocus),
                Number(outcome.Revenue?.BestRevenue),
                Cell(outcome.Revenue is { } revenue ? StrategyOf(revenue) : ""),
                Number(outcome.Plan.Cost),
                Number(deal.ItemPrice),
                deal.AcquisitionCost is null ? "" : Cell(_localizer[deal.IsDirectBuy ? "BrisageDirectBuy" : "BrisageCraft"]),
                Number(deal.Profit),
                Number(deal.Roi),
                Number(deal.BreakEvenCoefficient),
                Cell(StatusOf(outcome)),
            ]).Append("\r\n");
        }

        return text.ToString();
    }

    /// <summary>Writes the CSV of every item the filters keep to a file.</summary>
    /// <param name="path">The file.</param>
    public void ExportCsv(string path)
    {
        try
        {
            // With its byte order mark, so that a spreadsheet reads the accents.
            File.WriteAllText(path, Csv(), new UTF8Encoding(true));
            _toasts?.Show(new Toast(_localizer.Plural("BrisageCsvExported", _kept.Count), Tone.Success));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            _toasts?.Show(new Toast(_localizer["BrisageCsvFailed"], Tone.Danger));
        }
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

    private static string Digits(string text)
    {
        return new string([.. text.Where(c => char.IsDigit(c) || c == '-')]);
    }

    // A figure the filters ask is checked only once known: an item without a coefficient stays, saying so, unless only the
    // items that earn are kept.
    private static bool IsKept(Outcome outcome, BrisageFilter filter)
    {
        var deal = outcome.Deal;

        return (!filter.OnlyProfitable || deal.Profit > 0)
            && (filter.MinProfit is not { } minProfit || deal.Profit is not { } profit || profit >= minProfit)
            && (filter.MinRoi is not { } minRoi || deal.Roi is not { } roi || roi >= minRoi)
            && (deal.BreakEvenCoefficient is not { } breakEven || breakEven <= filter.MaxBreakEven);
    }

    private static int JetOf(Line line, BrisageJet jet)
    {
        return jet switch
        {
            BrisageJet.Low => line.Minimum,
            BrisageJet.High => line.Maximum,
            _ => Brisage.DefaultJet(line.Minimum, line.Maximum),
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

    // The items with a recipe whose lines give runes, named in the language, with the chips of their types.
    private void NameCandidates()
    {
        _says = null;
        _culture = _localizer.Culture;
        _detailFor = -1;

        var says = Says();
        var tables = _sources!.Tables;
        var typeNames = new Dictionary<int, string>();
        var candidates = new List<Candidate>();

        foreach (var itemId in _recipes!.All.Select(recipe => recipe.ResultId).Distinct())
        {
            if (!tables.Items.TryGetItem(itemId, out var item) || LinesOf(itemId) is not { Length: > 0 } lines)
                continue;

            if (!typeNames.TryGetValue(item.TypeId, out var typeName))
                typeNames[item.TypeId] = typeName = says.ItemType(item.TypeId);

            candidates.Add(new Candidate(itemId, says.Item(itemId), item.Level, item.TypeId, typeName, lines));
        }

        _candidates = [.. candidates];

        var used = _candidates.Select(candidate => candidate.TypeId).ToFrozenSet();
        var chips = new List<CraftChoiceViewModel> { new([], _localizer["CraftBatchEveryType"], ChooseType) };

        chips.AddRange(_equipment.Where(used.Contains).Select(type => new CraftChoiceViewModel([type], typeNames[type], ChooseType)));

        if (_weapons.Where(used.Contains).ToArray() is { Length: > 0 } weapons)
            chips.Add(new CraftChoiceViewModel(weapons, _localizer["CraftBatchWeapons"], ChooseType));

        Chips = chips;
        MarkChoices();
    }

    // An item's lines that give runes, in the pack's order: its own lines as the smithmagic pages read them (D632), and a
    // hunting weapon's line, which the earlier tool read as a line of 1 of its own characteristic.
    private ImmutableArray<Line> LinesOf(int itemId)
    {
        var tables = _sources!.Tables;
        var says = Says();
        var ranges = SmithmagicTables.RangesOf(tables, itemId).ToDictionary(range => range.CharacteristicId);
        var lines = ImmutableArray.CreateBuilder<Line>();
        var added = new HashSet<int>();

        foreach (var possible in tables.ItemEffects.EffectsOf(itemId))
        {
            var characteristic = possible.EffectId == BrisageRunes.HuntingEffectId
                ? BrisageRunes.HuntingCharacteristicId
                : tables.Effects.TryGetEffect(possible.EffectId, out var effect) ? effect.Characteristic : 0;

            if (!added.Add(characteristic) || BrisageRunes.Of(characteristic) is not { } rune)
                continue;

            if (characteristic == BrisageRunes.HuntingCharacteristicId)
                lines.Add(new Line(characteristic, 1, 1, rune, _localizer["BrisageHunting"]));
            else if (ranges.TryGetValue(characteristic, out var range))
                lines.Add(new Line(characteristic, range.Minimum, range.Maximum, rune, says.Characteristic(characteristic)));
        }

        return lines.ToImmutable();
    }

    private void MarkChoices()
    {
        foreach (var choice in Chips)
            choice.IsSelected = choice.Ids.Count == 0 ? _types.Count == 0 : choice.Ids.All(_types.Contains);
    }

    private void Rank(BrisageFilter filter)
    {
        var prices = _sources!.Prices;

        if (_plansVersion != prices.Version)
        {
            _plans.Clear();
            _plansVersion = prices.Version;
        }

        var outcomes = _candidates.Where(candidate => IsInRange(candidate, filter)).Select(Evaluate).Where(outcome => IsKept(outcome, filter)).ToList();

        outcomes.Sort(OrderOf(filter.Sort, filter.Ascending));
        _kept = outcomes;
        Rows = [.. outcomes.Take(RowsShown).Select(RowOf)];
        TopProfit = [.. outcomes.Where(outcome => outcome.Deal.Profit is not null).OrderByDescending(outcome => outcome.Deal.Profit).Take(TopCount)
            .Select((outcome, rank) => RankOf(outcome, rank, KamasText.Of(_localizer, outcome.Deal.Profit!.Value)))];
        TopRoi = [.. outcomes.Where(outcome => outcome.Deal.Roi is not null).OrderByDescending(outcome => outcome.Deal.Roi).Take(TopCount)
            .Select((outcome, rank) => RankOf(outcome, rank, Percent(outcome.Deal.Roi!.Value)))];

        var missing = outcomes.Count(outcome => outcome.Coefficient is null);

        Summary = outcomes.Count > RowsShown
            ? _localizer.Format("BrisageSummaryMore", RowsShown, outcomes.Count.ToString("N0", _localizer.Culture))
            : _localizer.Plural("BrisageSummary", outcomes.Count);

        if (missing > 0)
            Summary += " · " + _localizer.Plural("BrisageSummaryMissing", missing);

        EmptyText = _candidates.Length == 0 ? _localizer["BrisageNoItems"] : outcomes.Count == 0 ? _localizer["BrisageEmpty"] : "";
        CoefficientNote = Server.Length == 0 ? _localizer["BrisageNoServer"]
            : _sources.Coefficients is null || !Servers.Contains(Server, StringComparer.OrdinalIgnoreCase) ? _localizer.Format("BrisageNoCoefficients", Server)
            : "";
        FetchFilteredText = _localizer.Plural("BrisageFetchFiltered", outcomes.Count);
        RefreshFetchLists(outcomes);
        RefreshDetail();
    }

    private bool IsInRange(Candidate candidate, BrisageFilter filter)
    {
        return (_types.Count == 0 || _types.Contains(candidate.TypeId))
            && candidate.Level >= filter.MinLevel && candidate.Level <= filter.MaxLevel
            && (filter.Search.Length == 0 || candidate.Name.Contains(filter.Search, StringComparison.CurrentCultureIgnoreCase));
    }

    private Outcome Evaluate(Candidate candidate)
    {
        var prices = _sources!.Prices;
        var coefficient = Server.Length > 0 ? _sources.Coefficients?.Find(Server, candidate.ItemId) : null;
        var jets = new int[candidate.Lines.Length];
        var effects = new BrisageEffect[candidate.Lines.Length];
        var runePrices = new Dictionary<int, double>();
        var missing = new List<BrisageRune>();

        for (var index = 0; index < candidate.Lines.Length; index++)
        {
            var line = candidate.Lines[index];

            jets[index] = _jets.TryGetValue((candidate.ItemId, index), out var typed) ? typed : JetOf(line, Jet);
            effects[index] = new BrisageEffect(line.CharacteristicId, line.Minimum, line.Maximum, line.Rune);

            if (RunePriceOf(line.Rune.RuneId) is { } price)
                runePrices[line.Rune.RuneId] = price;
            else if (!missing.Contains(line.Rune))
                missing.Add(line.Rune);
        }

        var revenue = coefficient is not null && missing.Count == 0 ? Brisage.Revenue(effects, candidate.Level, coefficient.Value, jets, runePrices, Rounding) : null;
        var plan = PlanOf(candidate.ItemId);
        var deal = new BrisageDeal(plan.Cost, prices.UnitOf(candidate.ItemId), revenue?.BestRevenue, coefficient?.Value);

        return new Outcome(candidate, coefficient, jets, revenue, plan, deal, [.. missing]);
    }

    private long? RunePriceOf(int runeId)
    {
        return _overrides.TryGetValue(runeId, out var price) ? price : _sources!.Prices.UnitOf(runeId);
    }

    // One craft of the item, planned once until a price is recorded, as the batch plans it (D629).
    private Plan PlanOf(int itemId)
    {
        if (_plans.TryGetValue(itemId, out var known))
            return known;

        var root = CraftPlanner.Plan(_recipes!, itemId, 1, _sources!.Prices.LotsOf, FrozenSet<int>.Empty);
        var quantities = new Dictionary<int, long>();

        void Count(CraftNode node)
        {
            quantities[node.ItemId] = quantities.GetValueOrDefault(node.ItemId) + node.Quantity;

            foreach (var ingredient in node.Ingredients)
                Count(ingredient);
        }

        Count(root);

        var plan = new Plan(root.IsComplete ? root.KnownCost : null, root.KnownCost, CraftPlanner.ShoppingList(root).Count(line => !line.IsPriced), [.. quantities]);

        _plans[itemId] = plan;

        return plan;
    }

    private Comparison<Outcome> OrderOf(BrisageSort sort, bool ascending)
    {
        var names = StringComparer.Create(_localizer.Culture, true);

        int By(Outcome a, Outcome b)
        {
            return sort switch
            {
                BrisageSort.Name => ascending ? names.Compare(a.Candidate.Name, b.Candidate.Name) : names.Compare(b.Candidate.Name, a.Candidate.Name),
                BrisageSort.Level => ascending ? a.Candidate.Level.CompareTo(b.Candidate.Level) : b.Candidate.Level.CompareTo(a.Candidate.Level),
                BrisageSort.Type => ascending ? names.Compare(a.Candidate.TypeName, b.Candidate.TypeName) : names.Compare(b.Candidate.TypeName, a.Candidate.TypeName),
                BrisageSort.Coefficient => Compare(a.Coefficient?.Value, b.Coefficient?.Value, ascending),
                BrisageSort.Revenue => Compare(a.Revenue?.BestRevenue, b.Revenue?.BestRevenue, ascending),
                BrisageSort.Cost => Compare(a.Deal.AcquisitionCost, b.Deal.AcquisitionCost, ascending),
                BrisageSort.Roi => Compare(a.Deal.Roi, b.Deal.Roi, ascending),
                BrisageSort.BreakEven => Compare(a.Deal.BreakEvenCoefficient, b.Deal.BreakEvenCoefficient, ascending),
                _ => Compare(a.Deal.Profit, b.Deal.Profit, ascending),
            };
        }

        // An item whose profit is unknown goes last, whatever the column; then by name, then by item.
        return (a, b) =>
        {
            var complete = (a.Deal.Profit is not null).CompareTo(b.Deal.Profit is not null);

            if (complete != 0)
                return -complete;

            var by = By(a, b);

            if (by != 0)
                return by;

            var name = names.Compare(a.Candidate.Name, b.Candidate.Name);

            return name != 0 ? name : a.Candidate.ItemId.CompareTo(b.Candidate.ItemId);
        };
    }

    private string Percent(double value)
    {
        return _localizer.Format("BrisagePercent", value);
    }

    private string CoefficientText(KeptCoefficient? coefficient)
    {
        return coefficient is null ? _localizer["BrisageMissingCoefficient"] : Percent(coefficient.Value);
    }

    private string AgeOf(KeptCoefficient coefficient)
    {
        return _localizer.Format("BrisageCoefficientAge", coefficient.Server, Ago.Of(_localizer, "PriceSeen", coefficient.SourceDate, _sources!.Prices.Now), _localizer["BrisageSource" + (coefficient.Source == DofocusCoefficientSource.SourceName ? "Live" : "Har")]);
    }

    private string StrategyOf(BrisageRevenue revenue)
    {
        return revenue.BestFocus is { } best ? _localizer.Format("BrisageFocusOn", NameOf(best.Effect.CharacteristicId)) : _localizer["BrisageNoFocus"];
    }

    private string NameOf(int characteristicId)
    {
        return characteristicId == BrisageRunes.HuntingCharacteristicId ? _localizer["BrisageHunting"] : Says().Characteristic(characteristicId);
    }

    private string RuneNameOf(BrisageRune rune)
    {
        return rune.NameIn(_localizer.Culture.TwoLetterISOLanguageName);
    }

    private string StatusOf(Outcome outcome)
    {
        var parts = new List<string>();

        if (outcome.Coefficient is null)
            parts.Add(_localizer["BrisageMissingCoefficient"]);

        if (outcome.MissingRunes.Length > 0)
            parts.Add(_localizer.Format("BrisageMissingRunePrice", _localizer.Summary(outcome.MissingRunes.Select(RuneNameOf))));

        if (outcome.Deal.AcquisitionCost is null)
            parts.Add(_localizer["BrisageMissingCost"]);

        return string.Join(" · ", parts);
    }

    private string CostOf(BrisageDeal deal)
    {
        return deal.AcquisitionCost is { } cost ? _localizer.Format("BrisageCostOf", KamasText.Of(_localizer, cost), _localizer[deal.IsDirectBuy ? "BrisageDirectBuy" : "BrisageCraft"]) : "—";
    }

    private BrisageRowViewModel RowOf(Outcome outcome)
    {
        var culture = _localizer.Culture;
        var deal = outcome.Deal;
        var none = "—";
        var status = StatusOf(outcome);
        var tips = new List<string> { outcome.Candidate.Name };

        if (outcome.Coefficient is { } coefficient)
            tips.Add(AgeOf(coefficient));

        if (status.Length > 0)
            tips.Add(status);

        tips.Add(_localizer["BrisageRowTip"]);

        return new BrisageRowViewModel(row => Select(row.ItemId))
        {
            ItemId = outcome.Candidate.ItemId,
            Name = outcome.Candidate.Name,
            Icon = _icons?.Item(outcome.Candidate.ItemId),
            Level = outcome.Candidate.Level.ToString(culture),
            Type = outcome.Candidate.TypeName,
            Coefficient = outcome.Coefficient is { } known ? Percent(known.Value) : _localizer["BrisageCoefficientMissing"],
            CoefficientAge = outcome.Coefficient is { } kept ? Ago.Of(_localizer, "PriceSeen", kept.SourceDate, _sources!.Prices.Now) : "",
            Revenue = outcome.Revenue is { } revenue ? KamasText.Of(_localizer, revenue.BestRevenue) : none,
            Strategy = outcome.Revenue is { } best ? StrategyOf(best) : none,
            Cost = deal.AcquisitionCost is { } cost ? KamasText.Of(_localizer, cost) : none,
            CostKind = deal.AcquisitionCost is null ? "" : _localizer[deal.IsDirectBuy ? "BrisageDirectBuy" : "BrisageCraft"],
            Profit = deal.Profit is { } profit ? (profit > 0 ? "+" : "") + KamasText.Of(_localizer, profit) : none,
            Roi = deal.Roi is { } roi ? Percent(roi) : none,
            BreakEven = deal.BreakEvenCoefficient is { } breakEven ? Percent(breakEven) : none,
            Status = status,
            Tip = string.Join('\n', tips),
            IsMissingCoefficient = outcome.Coefficient is null,
            IsOldCoefficient = outcome.Coefficient is { } old && _sources!.Prices.Now - old.SourceDate > _oldCoefficient,
            IsProfitable = deal.Profit > 0,
            IsLoss = deal.Profit < 0,
            IsSelected = outcome.Candidate.ItemId == _selected,
        };
    }

    private BrisageRankViewModel RankOf(Outcome outcome, int rank, string value)
    {
        return new BrisageRankViewModel(Select)
        {
            ItemId = outcome.Candidate.ItemId,
            Rank = (rank + 1).ToString(_localizer.Culture),
            Name = outcome.Candidate.Name,
            Value = value,
        };
    }

    // The detail's item, reckoned again; its lines are made once an item, so that a box typed in keeps its focus.
    private void RefreshDetail()
    {
        if (_selected is not { } itemId || _candidates.FirstOrDefault(candidate => candidate.ItemId == itemId) is not { } candidate)
        {
            DetailName = "";
            Lines = [];
            Steps = [];
            _detailFor = -1;

            return;
        }

        var outcome = Evaluate(candidate);
        var fresh = _detailFor != itemId;

        if (fresh)
        {
            _detailFor = itemId;
            Lines = [.. candidate.Lines.Select((line, index) => new BrisageLineViewModel(OnJetTyped, OnPriceTyped)
            {
                Index = index,
                Characteristic = line.Name,
                Range = line.Minimum == line.Maximum ? line.Minimum.ToString(_localizer.Culture) : _localizer.Format("BrisageRange", line.Minimum, line.Maximum),
                RuneId = line.Rune.RuneId,
                Rune = RuneNameOf(line.Rune),
            })];
        }

        DetailName = candidate.Name;
        DetailHeader = _localizer.Format("BrisageDetailHeader", candidate.Level, candidate.TypeName);
        DetailCoefficient = outcome.Coefficient is { } coefficient ? $"{Percent(coefficient.Value)} · {AgeOf(coefficient)}" : _localizer["BrisageMissingCoefficient"];
        Strategy = outcome.Revenue is { } revenue ? StrategyOf(revenue) : StatusOf(outcome);

        var prices = _sources!.Prices;

        foreach (var line in Lines)
        {
            var computed = outcome.Revenue?.Lines[line.Index];
            var runeId = line.RuneId;
            var typed = _jets.ContainsKey((itemId, line.Index));
            var market = prices.UnitOf(runeId);
            var note = _overrides.ContainsKey(runeId) ? _localizer["BrisagePriceOwn"]
                : market is { } unit ? _localizer.Format("BrisagePriceMarket", KamasText.Of(_localizer, unit), prices.AgeOf(_localizer, runeId))
                : _localizer["BrisagePriceMissing"];

            line.Set(
                fresh || !typed ? outcome.Jets[line.Index].ToString(CultureInfo.InvariantCulture) : null,
                fresh ? (_overrides.TryGetValue(runeId, out var own) ? own.ToString(CultureInfo.InvariantCulture) : "") : null,
                note,
                !_overrides.ContainsKey(runeId) && (market is null || prices.IsStale(runeId)),
                computed is null ? "—" : computed.WithoutFocusQuantity.ToString("0.##", _localizer.Culture),
                computed is null ? "—" : KamasText.Of(_localizer, computed.WithoutFocusRevenue),
                computed?.FocusedQuantity is { } focused ? focused.ToString("0.##", _localizer.Culture) : "—",
                computed?.FocusedRevenue is { } focusRevenue ? KamasText.Of(_localizer, focusRevenue) : "—",
                outcome.Revenue?.BestFocus is { } best && ReferenceEquals(best, computed));
        }

        Steps = StepsOf(outcome);
    }

    private ImmutableArray<string> StepsOf(Outcome outcome)
    {
        var steps = ImmutableArray.CreateBuilder<string>();
        var deal = outcome.Deal;

        string Kamas(long? value)
        {
            return value is { } known ? KamasText.Of(_localizer, known) : "—";
        }

        steps.Add(_localizer.Format("BrisageStepCoefficient", CoefficientText(outcome.Coefficient)));

        if (outcome.Revenue is { } revenue)
        {
            steps.Add(_localizer.Format("BrisageStepWithout", Kamas(revenue.TotalWithoutFocus)));
            steps.Add(_localizer.Format("BrisageStepBest", StrategyOf(revenue), Kamas(revenue.BestRevenue)));
        }
        else
        {
            steps.Add(StatusOf(outcome));
        }

        steps.Add(_localizer.Format("BrisageStepCost", Kamas(outcome.Plan.Cost), Kamas(deal.ItemPrice), CostOf(deal)));

        if (deal.Profit is { } profit && deal.AcquisitionCost is { } cost && outcome.Revenue is { } best)
        {
            steps.Add(_localizer.Format("BrisageStepProfit", Kamas(best.BestRevenue), Kamas(cost), Kamas(profit)));

            if (deal.Roi is { } roi)
                steps.Add(_localizer.Format("BrisageStepRoi", Kamas(profit), Kamas(cost), Percent(roi)));

            if (deal.BreakEvenCoefficient is { } breakEven)
            {
                steps.Add(_localizer.Format("BrisageStepBreakEven", Percent(outcome.Coefficient!.Value), Kamas(cost), Kamas(best.BestRevenue), Percent(breakEven)));

                if (!deal.IsWithinBreakEvenLimit)
                    steps.Add(_localizer.Format("BrisageStepOverLimit", Brisage.MaxBreakEvenCoefficient));
            }
        }

        return steps.ToImmutable();
    }

    // The trips' lists (D628): the runes and the items kept, and the items' ingredients, for the prices; the items kept for the histories.
    private void RefreshFetchLists(List<Outcome> kept)
    {
        var prices = _sources!.Prices;
        var quantities = new Dictionary<int, long>();

        foreach (var outcome in kept)
        {
            foreach (var (itemId, quantity) in outcome.Plan.Items)
                quantities[itemId] = quantities.GetValueOrDefault(itemId) + quantity;

            foreach (var line in outcome.Candidate.Lines)
                quantities[line.Rune.RuneId] = quantities.GetValueOrDefault(line.Rune.RuneId) + 1;
        }

        double? ValueOf(int itemId)
        {
            return prices.UnitOf(itemId) is { } unit ? (double)unit * quantities[itemId] : null;
        }

        var missing = quantities.Keys.Where(item => prices.SeenAt(item) is null && !_overrides.ContainsKey(item)).ToList();
        var old = quantities.Keys.Where(item => prices.IsStale(item) && !_overrides.ContainsKey(item)).ToList();

        _needed = PriceFetchesViewModel.Ranked(missing.Concat(old).Distinct().Select(item => (item, ValueOf(item))));
        _all = PriceFetchesViewModel.Ranked(quantities.Keys.Select(item => (item, ValueOf(item))));
        _crafted = PriceFetchesViewModel.Ranked(kept.Select(outcome => (outcome.Candidate.ItemId, ValueOf(outcome.Candidate.ItemId))));

        var runes = kept.SelectMany(outcome => outcome.Candidate.Lines).Select(line => line.Rune.RuneId).Where(rune => !_overrides.ContainsKey(rune)).ToHashSet();

        Issues = PriceIssues.Say(_localizer, runes.Count(rune => prices.SeenAt(rune) is null), runes.Count(prices.IsStale), 0);
    }

    private async Task ImportAsync(ICoefficientSource source, CancellationToken cancellationToken)
    {
        if (_sources?.Coefficients is not { } coefficients)
        {
            Say(_localizer["BrisageNoBook"], true);

            return;
        }

        var kept = new CoefficientImport(0, 0, [], 0, 0);
        var itemIds = new HashSet<int>();
        string? said = null;
        var token = "";

        try
        {
            // Each part is kept as it comes, on the page's thread, so that a stop or a refusal keeps what came before it.
            await foreach (var reading in source.ReadAsync(cancellationToken))
            {
                kept = kept.With(coefficients.Import(reading, source.Name, _sources.Time.GetUtcNow()));
                itemIds.UnionWith(reading.Coefficients.Select(coefficient => coefficient.ItemId));

                if (source is DofocusCoefficientSource)
                    Say(_localizer.Format("BrisageFetchProgress", kept.Added, kept.Known), false);
            }

            var done = kept;
            token = source is HarCoefficientSource har ? TakeToken(har.AccessToken) : "";

            if (source is HarCoefficientSource && done.Answers == 0)
            {
                Say((_localizer["BrisageImportNoAnswer"] + " " + token).Trim(), token.Length == 0);

                return;
            }

            if (source is DofocusCoefficientSource)
                IsTokenExpired = false;

            // The server read follows what was imported, unless the player typed one of them.
            if (done.Servers.Length > 0 && !done.Servers.Contains(ServerText.Trim(), StringComparer.OrdinalIgnoreCase))
                ServerText = done.Servers[0];

            // How many of them the list shows is said once it is ranked again, below: an import of items the filters leave out
            // changes nothing in sight, and the player is told why.
            said = _localizer.Format("BrisageImported", done.Added, done.Known, _localizer.Summary(done.Servers));
        }
        catch (FormatException)
        {
            Say(_localizer["BrisageImportNotHar"], true);
        }
        catch (DofocusAccessException exception) when (exception.Failure is DofocusFailure.Expired)
        {
            IsTokenExpired = true;
            Say(_localizer.Format("BrisageTokenExpired", kept.Added), true);
        }
        catch (DofocusAccessException exception) when (exception.Failure is DofocusFailure.Policy)
        {
            Say(_localizer.Format("BrisageFetchPolicy", exception.Message), true);
        }
        catch (DofocusAccessException exception)
        {
            Say(_localizer.Format("BrisageFetchFailed", exception.Status == 0 ? "—" : exception.Status.ToString(CultureInfo.InvariantCulture), exception.Message), true);
        }
        catch (OperationCanceledException)
        {
            Say(_localizer.Format("BrisageFetchStopped", kept.Added), false);
        }
        finally
        {
            _signature = "";
            Refresh(_character);
        }

        if (said is null)
            return;

        Say((said + " " + _localizer.Format("BrisageImportedListed", _kept.Count(outcome => itemIds.Contains(outcome.Candidate.ItemId))) + " " + token).Trim(), false);
        _toasts?.Show(new Toast(ImportStatus, Tone.Success));
    }

    // The session a HAR's requests to DoFocus sent becomes the page's token, kept as the one typed is; what to say of it.
    private string TakeToken(string? access)
    {
        if (access is null)
            return "";

        _tokenSince = _sources?.Time.GetUtcNow() ?? DateTimeOffset.UtcNow;
        TokenText = access;
        IsTokenExpired = false;
        OnPropertyChanged(nameof(TokenStatus));

        return _localizer[_tokens is null || _tokens.Save(access) ? "BrisageTokenFromHar" : "BrisageTokenNotSaved"];
    }

    private void Say(string text, bool isError)
    {
        ImportStatus = text;
        IsImportError = isError;
    }

    private async Task FetchAsync(IReadOnlyList<int> itemIds)
    {
        if (IsFetching)
            return;

        if (!HasToken)
        {
            Say(_localizer["BrisageTokenMissing"], true);

            return;
        }

        if (Server.Length == 0)
        {
            Say(_localizer["BrisageNoServer"], true);

            return;
        }

        if (itemIds.Count == 0)
        {
            Say(_localizer["BrisageFetchNothing"], true);

            return;
        }

        using var fetch = new CancellationTokenSource();

        _fetch = fetch;
        IsFetching = true;
        Say(_localizer.Plural("BrisageFetching", itemIds.Count), false);

        try
        {
            var source = new DofocusCoefficientSource(_http ?? Client(), Server, itemIds, TokenText, _sources?.Time ?? TimeProvider.System);

            await ImportAsync(source, fetch.Token);
        }
        finally
        {
            _fetch = null;
            IsFetching = false;
        }
    }

    // DoFocus is asked with a client of the page's own: no cookie jar, no redirect followed, so that a login page shows as one.
    private HttpClient Client()
    {
        return _client ??= new HttpClient(new SocketsHttpHandler { UseCookies = false, AllowAutoRedirect = false, AutomaticDecompression = DecompressionMethods.All })
        {
            Timeout = TimeSpan.FromSeconds(30),
        };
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

    private void OnJetTyped(BrisageLineViewModel line)
    {
        if (_selected is not { } itemId)
            return;

        if (int.TryParse(line.JetText.Trim(), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var jet))
            _jets[(itemId, line.Index)] = jet;
        else
            _jets.Remove((itemId, line.Index));

        _jetsVersion++;
        Refresh(_character);
    }

    private void OnPriceTyped(BrisageLineViewModel line)
    {
        if (long.TryParse(Digits(line.PriceText), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var price) && price > 0)
            _overrides[line.RuneId] = price;
        else
            _overrides.Remove(line.RuneId);

        _plansVersion = -1;
        Changed();
    }

    [RelayCommand]
    private void SortBy(BrisageSort sort)
    {
        // The same column again turns the order; another starts as a reader expects: the most first, names and types from A,
        // the break-even coefficient from the least.
        IsAscending = Sort == sort ? !IsAscending : sort is BrisageSort.Name or BrisageSort.Type or BrisageSort.BreakEven;
        Sort = sort;
        Changed();
    }

    [RelayCommand]
    private void ChooseJet(BrisageJet jet)
    {
        Jet = jet;
        _detailFor = -1;
        Changed();
    }

    [RelayCommand]
    private void ChooseRounding(RuneRounding rounding)
    {
        Rounding = rounding;
        Changed();
    }

    [RelayCommand]
    private void ChooseServer(string server)
    {
        ServerText = server;
    }

    [RelayCommand]
    private void ResetJets()
    {
        if (_selected is { } itemId)
        {
            foreach (var key in _jets.Keys.Where(key => key.ItemId == itemId).ToList())
                _jets.Remove(key);
        }

        _jetsVersion++;
        _detailFor = -1;
        Refresh(_character);
    }

    [RelayCommand]
    private void OpenCraft()
    {
        if (_selected is { } itemId)
            _openCraft(itemId);
    }

    [RelayCommand]
    private void CloseDetail()
    {
        _selected = null;
        Refresh(_character);
    }

    [RelayCommand]
    private void CopyCsv()
    {
        if (_copy is null)
            return;

        _copy(Csv());
        _toasts?.Show(new Toast(_localizer.Plural("BrisageCsvCopied", _kept.Count), Tone.Success));
    }

    [RelayCommand]
    private void ForgetToken()
    {
        TokenText = "";
        _tokens?.Save(null);
        IsTokenExpired = false;
        Say(_localizer["BrisageTokenForgotten"], false);
    }

    [RelayCommand]
    private async Task TestTokenAsync()
    {
        // One item, one request: the selected one, else the first row.
        var itemId = _selected ?? _kept.FirstOrDefault()?.Candidate.ItemId;

        await FetchAsync(itemId is { } id ? [id] : []);
    }

    [RelayCommand]
    private async Task FetchSelectedAsync()
    {
        if (_selected is not { } itemId)
        {
            Say(_localizer["BrisageFetchNoSelection"], true);

            return;
        }

        await FetchAsync([itemId]);
    }

    [RelayCommand]
    private async Task FetchFilteredAsync()
    {
        await FetchAsync([.. _kept.Select(outcome => outcome.Candidate.ItemId)]);
    }

    [RelayCommand]
    private void StopFetch()
    {
        _fetch?.Cancel();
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

    partial void OnMinProfitTextChanged(string value)
    {
        Changed();
    }

    partial void OnMinRoiTextChanged(string value)
    {
        Changed();
    }

    partial void OnMaxBreakEvenTextChanged(string value)
    {
        Changed();
    }

    partial void OnOnlyProfitableChanged(bool value)
    {
        Changed();
    }

    partial void OnServerTextChanged(string value)
    {
        Changed();
    }

    partial void OnTokenTextChanged(string value)
    {
        IsTokenExpired = false;
    }

    // A line of an item that gives a rune: its characteristic, its range, its rune and its name.
    private sealed record Line(int CharacteristicId, int Minimum, int Maximum, BrisageRune Rune, string Name);

    // An item with a recipe whose lines give runes, named in the language.
    private sealed record Candidate(int ItemId, string Name, int Level, int TypeId, string TypeName, ImmutableArray<Line> Lines);

    // One craft of an item: its cost once every ingredient has a price, what is known of it, how many lack one, and every item of its tree with how many of it the craft takes.
    private sealed record Plan(long? Cost, long KnownCost, int Missing, KeyValuePair<int, long>[] Items);

    // An item reckoned: its coefficient, the rolls read, what breaking brings, its plan, its deal and the runes without a price.
    private sealed record Outcome(Candidate Candidate, KeptCoefficient? Coefficient, int[] Jets, BrisageRevenue? Revenue, Plan Plan, BrisageDeal Deal, ImmutableArray<BrisageRune> MissingRunes);
}
