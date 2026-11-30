using System.Collections.Frozen;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using D3B.App.Controls;
using D3B.App.Localization;
using D3B.App.ViewModels.Market;
using D3B.Bot.Farming;
using D3B.Bot.Market;
using D3B.Data.Monsters;

namespace D3B.App.ViewModels.Farming;

/// <summary>The farming page, a tab of the editor: the monsters ranked by what their drops are worth over a number of fights, the resources, and the character's fights against the forecast (D598).</summary>
/// <remarks>
/// <para>
/// The player's model: every fight is against a group holding exactly one of the monster, so that a drop of chance p comes
/// p × N times over N fights (<see cref="FarmingForecasts"/>); p is the table's percentage times the prospecting over 100,
/// times the bonus, at most certain, nothing under the drop's threshold (<see cref="DropRates"/>). Its worth is that count
/// times the marketplace's price of one; an hour's, once the character's fights tell how long one lasts.
/// </para>
/// <para>
/// Each drop and resource also says how much of it the marketplace sells, from its sales history (D600): a day over the
/// month, the last 24 hours and the week in its tooltip, and the days selling what the fights bring takes at the month's
/// rate, flagged past <see cref="OversuppliedAfterDays"/>. The ranking stays by worth; the resources may be sorted by both.
/// </para>
/// <para>
/// Read with the window's refresh while its tab shows; the ranking is made again only when an input, a price, a history,
/// the loot or the language changed.
/// </para>
/// </remarks>
internal sealed partial class FarmingViewModel : ObservableObject
{
    private const int RowsShown = 150;
    private const int FetchedAtMost = 100;
    private const int LevelCap = 200;

    /// <summary>How many days selling what the fights bring may take before the page flags the item as more than the marketplace takes (D600).</summary>
    public const double OversuppliedAfterDays = 7;

    private readonly Localizer _localizer;
    private readonly Toasts? _toasts;
    private ProfitSources? _sources;
    private MonsterDropCatalog? _drops;
    private SubAreaMonsters? _subAreas;
    private GameIcons? _icons;
    private GameTextFormatter? _says;
    private FrozenDictionary<int, (int Least, int Most)> _levels = FrozenDictionary<int, (int, int)>.Empty;
    private IReadOnlyList<int> _monsters = [];
    private FrozenSet<int> _guardians = FrozenSet<int>.Empty;
    private FrozenSet<int> _archmonsters = FrozenSet<int>.Empty;
    private string _signature = "";
    private int _lootVersion;
    private int _historyVersion;
    private CultureInfo? _culture;
    private IReadOnlyList<int> _toFetch = [];
    private IReadOnlySet<int>? _zones;
    private bool _fetching;

    /// <summary>Gets the app's texts.</summary>
    public Localizer Localizer => _localizer;

    /// <summary>Gets the client's kamas glyph, which the figures stand beside.</summary>
    [ObservableProperty]
    public partial Avalonia.Media.IImage? KamasGlyph { get; private set; }

    /// <summary>Gets the characters whose level, prospecting and fights the page may read.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<ProfitCharacterViewModel> Characters { get; private set; } = [];

    /// <summary>Gets the character chosen.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CharacterName))]
    public partial ProfitCharacterViewModel? Character { get; private set; }

    /// <summary>Gets or sets the prospecting assumed, as typed.</summary>
    [ObservableProperty]
    public partial string ProspectingText { get; set; } = FarmingInputs.BaseProspecting.ToString(CultureInfo.InvariantCulture);

    /// <summary>Gets or sets the bonus to drops assumed, in percent, as typed.</summary>
    [ObservableProperty]
    public partial string BonusText { get; set; } = "0";

    /// <summary>Gets or sets how many fights, as typed.</summary>
    [ObservableProperty]
    public partial string FightsText { get; set; } = FarmingInputs.DefaultFights.ToString(CultureInfo.InvariantCulture);

    /// <summary>Gets or sets the least level of the monsters ranked, as typed.</summary>
    [ObservableProperty]
    public partial string MinLevelText { get; set; } = "1";

    /// <summary>Gets or sets the most level of the monsters ranked, as typed.</summary>
    [ObservableProperty]
    public partial string MaxLevelText { get; set; } = LevelCap.ToString(CultureInfo.InvariantCulture);

    /// <summary>Gets or sets what the search looks for: a monster's or a resource's name.</summary>
    [ObservableProperty]
    public partial string Search { get; set; } = "";

    /// <summary>Gets or sets whether only the monsters of the character's fighting profile's sub-areas are ranked.</summary>
    [ObservableProperty]
    public partial bool OnlyProfileZones { get; set; }

    /// <summary>Gets or sets whether the dungeons' guardians, the bosses, are left out: a fighting profile does not meet them.</summary>
    [ObservableProperty]
    public partial bool HideGuardians { get; set; } = true;

    /// <summary>Gets or sets whether the archmonsters are left out: they appear too rarely to farm.</summary>
    [ObservableProperty]
    public partial bool HideArchmonsters { get; set; } = true;

    /// <summary>Gets whether the character's profile names its sub-areas, so that the switch may be set.</summary>
    [ObservableProperty]
    public partial bool CanUseProfileZones { get; private set; }

    /// <summary>Gets what the switch reads, or why it cannot.</summary>
    [ObservableProperty]
    public partial string ProfileZonesTip { get; private set; } = "";

    /// <summary>Gets the grades the drops may be read at, the average first.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<FarmingChoiceViewModel> Grades { get; private set; } = [];

    /// <summary>Gets the areas the monsters live in, every one first.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<FarmingChoiceViewModel> Areas { get; private set; } = [];

    /// <summary>Gets the sub-areas of the area chosen, every one first.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<FarmingChoiceViewModel> SubAreas { get; private set; } = [];

    /// <summary>Gets the grade chosen.</summary>
    [ObservableProperty]
    public partial FarmingChoiceViewModel? Grade { get; private set; }

    /// <summary>Gets the area chosen.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasArea))]
    public partial FarmingChoiceViewModel? Area { get; private set; }

    /// <summary>Gets the sub-area chosen.</summary>
    [ObservableProperty]
    public partial FarmingChoiceViewModel? SubArea { get; private set; }

    /// <summary>Gets what the page shows.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsMonsters), nameof(ShowsResources), nameof(ShowsCalibration))]
    public partial FarmingTab Tab { get; private set; }

    /// <summary>Gets the column the ranking is sorted by.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SortsByValue), nameof(SortsByPerHour), nameof(SortsByName), nameof(SortsByLevel))]
    public partial FarmingSort Sort { get; private set; }

    /// <summary>Gets whether the ranking is sorted the smallest first.</summary>
    [ObservableProperty]
    public partial bool IsAscending { get; private set; }

    /// <summary>Gets the column the resources are sorted by.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SortsResourcesByValue), nameof(SortsResourcesByVolume), nameof(SortsResourcesByDaysToSell))]
    public partial FarmingResourceSort ResourceSort { get; private set; }

    /// <summary>Gets whether the resources are sorted the smallest first.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResourceSortArrow))]
    public partial bool AreResourcesAscending { get; private set; }

    /// <summary>Gets the monsters ranked, as many as shown.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<FarmingMonsterViewModel> Monsters { get; private set; } = [];

    /// <summary>Gets the resources, each with the monster that drops it the most.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<FarmingResourceViewModel> Resources { get; private set; } = [];

    /// <summary>Gets the character's fights against the forecast.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasCalibration))]
    public partial IReadOnlyList<CalibrationRowViewModel> Calibration { get; private set; } = [];

    /// <summary>Gets what the ranking counts, said.</summary>
    [ObservableProperty]
    public partial string Summary { get; private set; } = "";

    /// <summary>Gets how long the character's fights last, said, or why no hour's rate shows.</summary>
    [ObservableProperty]
    public partial string FightSpeed { get; private set; } = "";

    /// <summary>Gets the value column's heading, which names the fights counted.</summary>
    [ObservableProperty]
    public partial string ValueHeading { get; private set; } = "";

    /// <summary>Gets the items that lack a price, or have an old one, said.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasIssues))]
    public partial string Issues { get; private set; } = "";

    /// <summary>Gets whether the prices may be fetched now.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(FetchPricesCommand))]
    public partial bool CanFetch { get; private set; }

    /// <summary>Gets why the prices may not be fetched, or how they would be.</summary>
    [ObservableProperty]
    public partial string FetchTip { get; private set; } = "";

    /// <summary>Gets whether the pack holds the drops.</summary>
    [ObservableProperty]
    public partial bool IsAvailable { get; private set; }

    /// <summary>Gets what the page says while it cannot rank.</summary>
    [ObservableProperty]
    public partial string Unavailable { get; private set; } = "";

    /// <summary>Gets whether the ranking is empty under the filters.</summary>
    [ObservableProperty]
    public partial bool IsEmpty { get; private set; }

    /// <summary>Gets the formula, for the tooltips that explain the figures.</summary>
    public string Formula => _localizer["FarmingFormula"];

    /// <summary>Gets the character chosen's name, or the page's word for none.</summary>
    public string CharacterName => Character?.Name ?? _localizer["FarmingNoCharacter"];

    /// <summary>Gets whether an area is chosen, so that its sub-areas may be.</summary>
    public bool HasArea => Area?.Id is not null;

    /// <summary>Gets whether the monsters ranked show.</summary>
    public bool ShowsMonsters => Tab is FarmingTab.Monsters;

    /// <summary>Gets whether the resources show.</summary>
    public bool ShowsResources => Tab is FarmingTab.Resources;

    /// <summary>Gets whether the calibration shows.</summary>
    public bool ShowsCalibration => Tab is FarmingTab.Calibration;

    /// <summary>Gets whether the character fought a monster with drops.</summary>
    public bool HasCalibration => Calibration.Count > 0;

    /// <summary>Gets whether an item lacks a price or has an old one.</summary>
    public bool HasIssues => Issues.Length > 0;

    /// <summary>Gets whether the ranking is by worth.</summary>
    public bool SortsByValue => Sort is FarmingSort.Value;

    /// <summary>Gets whether the ranking is by worth an hour.</summary>
    public bool SortsByPerHour => Sort is FarmingSort.PerHour;

    /// <summary>Gets whether the ranking is by name.</summary>
    public bool SortsByName => Sort is FarmingSort.Name;

    /// <summary>Gets whether the ranking is by level.</summary>
    public bool SortsByLevel => Sort is FarmingSort.Level;

    /// <summary>Gets the sort's arrow, the way it goes.</summary>
    public string SortArrow => IsAscending ? "▲" : "▼";

    /// <summary>Gets whether the resources are sorted by worth.</summary>
    public bool SortsResourcesByValue => ResourceSort is FarmingResourceSort.Value;

    /// <summary>Gets whether the resources are sorted by what the marketplace sells a day.</summary>
    public bool SortsResourcesByVolume => ResourceSort is FarmingResourceSort.Volume;

    /// <summary>Gets whether the resources are sorted by the days selling them takes.</summary>
    public bool SortsResourcesByDaysToSell => ResourceSort is FarmingResourceSort.DaysToSell;

    /// <summary>Gets the resources' sort's arrow, the way it goes.</summary>
    public string ResourceSortArrow => AreResourcesAscending ? "▲" : "▼";

    /// <summary>Initializes a new instance of the <see cref="FarmingViewModel"/> class.</summary>
    /// <param name="localizer">The app's texts.</param>
    /// <param name="toasts">What the app says briefly, if it says.</param>
    public FarmingViewModel(Localizer localizer, Toasts? toasts = null)
    {
        _localizer = localizer;
        _toasts = toasts;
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
        _drops = sources.Drops;
        _subAreas = sources.SubAreaMonsters;
        _icons = GameIcons.Of(sources.Tables);
        KamasGlyph = _icons?.Glyph(D3B.Data.Icons.GameGlyph.Kamas);

        if (sources.Loot is { } loot)
            loot.Recorded += (_, _) => Interlocked.Increment(ref _lootVersion);

        // Recorded on a relay's thread: the page reads the version on its own.
        if (sources.History is { } history)
            history.Changed += (_, _) => Interlocked.Increment(ref _historyVersion);

        if (_drops is not null)
        {
            _monsters = [.. _drops.All.Select(drop => drop.MonsterId).Distinct()];
            _levels = _monsters.ToFrozenDictionary(monster => monster, LevelsOf);
            _guardians = GuardiansOf(sources.Tables);
            _archmonsters = sources.Tables.Monsters.Monsters.ToArray().Where(monster => monster.Properties.HasFlag(MonsterProperties.IsMiniBoss)).Select(monster => monster.Id).ToFrozenSet();
        }

        _culture = null;
        _signature = "";
        Update();
    }

    /// <summary>Chooses the character whose level, prospecting and fights the page reads.</summary>
    /// <param name="key">The character.</param>
    public void ChooseCharacter(D3B.Bot.Characters.CharacterKey key)
    {
        if (Characters.FirstOrDefault(character => character.Key == key) is { } found)
            Choose(found);
    }

    private static int Parse(string text, CultureInfo culture, int fallback, int least, int most)
    {
        return int.TryParse(text, NumberStyles.Integer, culture, out var value) ? Math.Clamp(value, least, most) : fallback;
    }

    private (int Least, int Most) LevelsOf(int monster)
    {
        var levels = new List<int>();

        for (var grade = 1; grade <= 10 && _sources!.Tables.Monsters.TryGetGrade(monster, grade, out var found); grade++)
            levels.Add(found.Level);

        return levels.Count > 0 ? (levels.Min(), levels.Max()) : (0, 0);
    }

    private GameTextFormatter Says()
    {
        return _says ??= new GameTextFormatter(_localizer, _sources?.World, _sources?.Texts, _sources?.Tables);
    }

    private FarmingInputs Inputs()
    {
        var culture = _localizer.Culture;
        var bonus = double.TryParse(BonusText, NumberStyles.Float, culture, out var typed) ? Math.Clamp(typed, -100, 1_000) : 0;

        return new FarmingInputs
        {
            Fights = Parse(FightsText, culture, FarmingInputs.DefaultFights, 1, 10_000_000),
            Prospecting = Parse(ProspectingText, culture, FarmingInputs.BaseProspecting, 0, 10_000),
            BonusPercent = bonus,
            Grade = Grade?.Id,
        };
    }

    private void Update()
    {
        if (_sources is null)
        {
            IsAvailable = false;
            Unavailable = _localizer["FarmingWaiting"];

            return;
        }

        IsAvailable = _drops is not null;
        Unavailable = _drops is null ? _localizer["FarmingNoDrops"] : "";
        RefreshCharacters();

        if (_drops is null)
            return;

        if (!_localizer.Culture.Equals(_culture))
        {
            _culture = _localizer.Culture;
            _says = null;
            RefreshChoices();
            OnPropertyChanged(nameof(Formula));
        }

        Rank();
    }

    private void RefreshCharacters()
    {
        var characters = ProfitCharacters.Of(_localizer, _sources!, Choose);

        if (characters.Select(character => (character.Key, character.Detail, character.Prospecting)).SequenceEqual(Characters.Select(character => (character.Key, character.Detail, character.Prospecting))))
            return;

        var wanted = Character?.Key ?? characters.FirstOrDefault(character => character.IsOnline)?.Key;
        var first = Character is null;

        foreach (var character in characters)
            character.IsSelected = character.Key == wanted;

        Characters = characters;
        Character = characters.FirstOrDefault(character => character.IsSelected);

        if (first && Character is { } chosen)
            Adopt(chosen);

        RefreshZones();
    }

    private void Choose(ProfitCharacterViewModel character)
    {
        foreach (var each in Characters)
            each.IsSelected = each == character;

        Character = character;
        Adopt(character);
        RefreshZones();
        Rank();
    }

    // A character chosen gives the page its prospecting and level, which the player may change after.
    private void Adopt(ProfitCharacterViewModel character)
    {
        ProspectingText = (character.Prospecting ?? FarmingInputs.BaseProspecting).ToString(_localizer.Culture);
        MaxLevelText = (character.Level ?? LevelCap).ToString(_localizer.Culture);
    }

    private void RefreshZones()
    {
        if (Character is not { } character)
        {
            CanUseProfileZones = false;
            ProfileZonesTip = _localizer["FarmingNoCharacter"];
            _zones = null;
            OnlyProfileZones = false;

            return;
        }

        var why = ProfileZones.Of(_sources!, character.Key, out var zones);

        CanUseProfileZones = why is null;
        ProfileZonesTip = why is null ? _localizer.Plural("FarmingZonesTip", zones.Count) : _localizer[why];
        _zones = why is null ? zones : null;

        if (why is not null)
            OnlyProfileZones = false;
    }

    private void RefreshChoices()
    {
        var says = Says();
        var grades = new List<FarmingChoiceViewModel> { new(null, _localizer["FarmingGradeAverage"], ChooseGrade) };

        grades.AddRange(Enumerable.Range(1, 5).Select(grade => new FarmingChoiceViewModel(grade, _localizer.Format("FarmingGrade", grade), ChooseGrade)));

        var gradeId = Grade?.Id;

        Grades = grades;
        Grade = grades.First(grade => grade.Id == gradeId);
        Grade.IsSelected = true;

        var areas = new List<FarmingChoiceViewModel> { new(null, _localizer["FarmingEveryArea"], ChooseArea) };
        var areaIds = new HashSet<int>();

        if (_subAreas is not null && _sources!.World is { } world)
        {
            foreach (var monster in _monsters)
            {
                foreach (var subArea in _subAreas.SubAreasOf(monster))
                {
                    if (world.Atlas.TryGetSubArea(subArea, out var found))
                        areaIds.Add(found.AreaId);
                }
            }
        }

        areas.AddRange(areaIds.Select(id => new FarmingChoiceViewModel(id, says.Area(id), ChooseArea)).OrderBy(area => area.Name, StringComparer.Create(_localizer.Culture, true)));

        var areaId = Area?.Id;

        Areas = areas;
        Area = areas.FirstOrDefault(area => area.Id == areaId) ?? areas[0];
        Area.IsSelected = true;
        RefreshSubAreas();
    }

    private void RefreshSubAreas()
    {
        var subAreas = new List<FarmingChoiceViewModel> { new(null, _localizer["FarmingEverySubArea"], ChooseSubArea) };

        if (Area?.Id is { } area && _sources!.World is { } world)
        {
            var ids = new HashSet<int>();

            foreach (var monster in _monsters)
            {
                foreach (var subArea in _subAreas?.SubAreasOf(monster) ?? [])
                {
                    if (world.Atlas.TryGetSubArea(subArea, out var found) && found.AreaId == area)
                        ids.Add(subArea);
                }
            }

            subAreas.AddRange(ids.Select(id => new FarmingChoiceViewModel(id, Says().SubAreaName(id), ChooseSubArea)).OrderBy(subArea => subArea.Name, StringComparer.Create(_localizer.Culture, true)));
        }

        var subAreaId = SubArea?.Id;

        SubAreas = subAreas;
        SubArea = subAreas.FirstOrDefault(subArea => subArea.Id == subAreaId) ?? subAreas[0];
        SubArea.IsSelected = true;
    }

    private void ChooseGrade(FarmingChoiceViewModel grade)
    {
        Select(Grades, grade);
        Grade = grade;
        Rank();
    }

    private void ChooseArea(FarmingChoiceViewModel area)
    {
        Select(Areas, area);
        Area = area;
        SubArea = null;
        RefreshSubAreas();
        Rank();
    }

    private void ChooseSubArea(FarmingChoiceViewModel subArea)
    {
        Select(SubAreas, subArea);
        SubArea = subArea;
        Rank();
    }

    private static void Select(IEnumerable<FarmingChoiceViewModel> choices, FarmingChoiceViewModel chosen)
    {
        foreach (var choice in choices)
            choice.IsSelected = choice == chosen;
    }

    // The bosses the dungeons name, and the monsters the client flags as bosses; a pack without dungeons gives the flags alone.
    private static FrozenSet<int> GuardiansOf(D3B.Data.GameTables tables)
    {
        var guardians = tables.Monsters.Monsters.ToArray().Where(monster => monster.Properties.HasFlag(MonsterProperties.IsBoss)).Select(monster => monster.Id).ToHashSet();

        try
        {
            guardians.UnionWith(tables.Dungeons.Bosses.ToArray());
        }
        catch (KeyNotFoundException)
        {
            // An older pack holds no dungeons.
        }

        return guardians.ToFrozenSet();
    }

    private bool IsKept(int monster, int least, int most, string search)
    {
        var (low, high) = _levels.GetValueOrDefault(monster);

        if (high < least || low > most)
            return false;

        if (HideGuardians && _guardians.Contains(monster))
            return false;

        if (HideArchmonsters && _archmonsters.Contains(monster))
            return false;

        var places = _subAreas?.SubAreasOf(monster) ?? [];

        if (SubArea?.Id is { } subArea && !places.Contains(subArea))
            return false;

        if (Area?.Id is { } area && SubArea?.Id is null && (_sources!.World is not { } world || !places.Any(place => world.Atlas.TryGetSubArea(place, out var found) && found.AreaId == area)))
            return false;

        if (OnlyProfileZones && _zones is { } zones && !places.Any(zones.Contains))
            return false;

        return search.Length == 0
            || Says().Monster(monster).Contains(search, StringComparison.CurrentCultureIgnoreCase)
            || _drops!.OfMonster(monster).Any(drop => !drop.HasCriteria && Says().Item(drop.ItemId).Contains(search, StringComparison.CurrentCultureIgnoreCase));
    }

    private TimeSpan AverageFight()
    {
        if (Character is not { } character || _sources?.Loot is not { } loot)
            return TimeSpan.Zero;

        var fights = loot.Of(character.Key).Where(fight => fight.Duration > TimeSpan.Zero).ToList();

        return fights.Count > 0 ? TimeSpan.FromTicks((long)fights.Average(fight => fight.Duration.Ticks)) : TimeSpan.Zero;
    }

    private void Rank()
    {
        if (_sources is null || _drops is null)
            return;

        var culture = _localizer.Culture;
        var inputs = Inputs();
        var least = Parse(MinLevelText, culture, 1, 0, 10_000);
        var most = Parse(MaxLevelText, culture, LevelCap, 0, 10_000);
        var search = Search.Trim();
        var signature = string.Join('|', inputs, least, most, search, OnlyProfileZones, HideGuardians, HideArchmonsters, Area?.Id, SubArea?.Id, Character?.Key, Sort, IsAscending, ResourceSort, AreResourcesAscending, culture.Name, _sources.Prices.Version, Volatile.Read(ref _historyVersion), Volatile.Read(ref _lootVersion), _sources.Prices.Now.Ticks / TimeSpan.TicksPerHour);

        RefreshFetch();

        if (signature == _signature)
            return;

        _signature = signature;

        var prices = _sources.Prices;
        var kept = _monsters.Where(monster => IsKept(monster, least, most, search)).ToList();
        var ranked = FarmingForecasts.Rank(_drops, kept, inputs, prices.UnitOf);
        var fight = AverageFight();
        var sorted = Sorted(ranked, fight);

        Monsters = [.. sorted.Take(RowsShown).Select((forecast, index) => MonsterOf(forecast, index + 1, fight))];
        Resources = [.. SortedResources(FarmingForecasts.BestByResource(ranked)).Take(RowsShown).Select(resource => ResourceOf(resource.Source, resource.Volume))];
        IsEmpty = ranked.Count == 0;
        ValueHeading = _localizer.Format("FarmingValueHeading", inputs.Fights.ToString("N0", culture));
        Summary = ranked.Count > RowsShown
            ? _localizer.Format("FarmingSummaryMore", RowsShown, ranked.Count.ToString("N0", culture))
            : _localizer.Plural("FarmingSummary", ranked.Count);
        FightSpeed = fight > TimeSpan.Zero
            ? _localizer.Format("FarmingFightSpeed", fight.TotalSeconds.ToString("N0", culture), _sources.Loot!.Of(Character!.Key).Count)
            : _localizer["FarmingNoFightSpeed"];
        RefreshCalibration(inputs);
        RefreshIssues(sorted.Take(RowsShown));
    }

    private IEnumerable<MonsterForecast> Sorted(IReadOnlyList<MonsterForecast> ranked, TimeSpan fight)
    {
        var names = StringComparer.Create(_localizer.Culture, true);

        IOrderedEnumerable<MonsterForecast> ordered = (Sort, IsAscending) switch
        {
            (FarmingSort.Name, false) => ranked.OrderByDescending(forecast => Says().Monster(forecast.MonsterId), names),
            (FarmingSort.Name, true) => ranked.OrderBy(forecast => Says().Monster(forecast.MonsterId), names),
            (FarmingSort.Level, false) => ranked.OrderByDescending(forecast => _levels.GetValueOrDefault(forecast.MonsterId).Least),
            (FarmingSort.Level, true) => ranked.OrderBy(forecast => _levels.GetValueOrDefault(forecast.MonsterId).Least),
            (FarmingSort.PerHour, false) => ranked.OrderByDescending(forecast => forecast.PerHour(fight) ?? 0),
            (FarmingSort.PerHour, true) => ranked.OrderBy(forecast => forecast.PerHour(fight) ?? 0),
            (_, true) => ranked.OrderBy(forecast => forecast.Value),
            _ => ranked.OrderByDescending(forecast => forecast.Value),
        };

        return ordered.ThenBy(forecast => forecast.MonsterId);
    }

    // The resources by the column chosen; those without a history last whichever way the volume or the days go.
    private IEnumerable<(ResourceSource Source, FarmingVolumeViewModel Volume)> SortedResources(IReadOnlyList<ResourceSource> sources)
    {
        var resources = sources.Select((source, index) => (Source: source, Volume: VolumeOf(source.ItemId, source.Drop.Expected), Index: index)).ToList();

        IOrderedEnumerable<(ResourceSource Source, FarmingVolumeViewModel Volume, int Index)> ordered = (ResourceSort, AreResourcesAscending) switch
        {
            (FarmingResourceSort.Volume, false) => resources.OrderBy(resource => resource.Volume.IsUnknown).ThenByDescending(resource => resource.Volume.PerDay),
            (FarmingResourceSort.Volume, true) => resources.OrderBy(resource => resource.Volume.IsUnknown).ThenBy(resource => resource.Volume.PerDay),
            (FarmingResourceSort.DaysToSell, false) => resources.OrderBy(resource => resource.Volume.IsUnknown).ThenByDescending(resource => resource.Volume.DaysValue),
            (FarmingResourceSort.DaysToSell, true) => resources.OrderBy(resource => resource.Volume.IsUnknown).ThenBy(resource => resource.Volume.DaysValue),

            // The worth's order is the forecasts' own: the most worth first, those without a price last by count.
            (_, true) => resources.OrderByDescending(resource => resource.Index),
            _ => resources.OrderBy(resource => resource.Index),
        };

        return ordered.ThenBy(resource => resource.Index).Select(resource => (resource.Source, resource.Volume));
    }

    // What the marketplace sells of an item, and the days selling a count of it takes, from its last history.
    private FarmingVolumeViewModel VolumeOf(int itemId, double count)
    {
        var culture = _localizer.Culture;

        if (_sources?.History?.Of(itemId) is not { } history)
            return new FarmingVolumeViewModel { SoldPerDay = "—", DaysToSell = "—", Tip = _localizer["FarmingVolumeUnknown"] };

        var perDay = history.SoldPerDay(ItemHistory.Month);
        var days = history.DaysToSell(count);
        var today = history.SeenAt.UtcDateTime.Date;
        var sold = history.Days.GroupBy(sale => sale.Time.UtcDateTime.Date).ToDictionary(day => day.Key, day => day.Sum(sale => (double)sale.Quantity));

        return new FarmingVolumeViewModel
        {
            SoldPerDay = KamasText.Count(culture, perDay),
            DaysToSell = double.IsPositiveInfinity(days) ? "∞" : _localizer.Format("FarmingDaysValue", KamasText.Count(culture, days)),
            Tip = _localizer.Format(
                "FarmingVolumeTip",
                history.SoldLastDay.ToString("N0", culture),
                KamasText.Count(culture, history.SoldPerDay(ItemHistory.Week)),
                KamasText.Count(culture, perDay),
                history.AveragePrice(ItemHistory.Week) is { } week ? KamasText.Of(_localizer, week) : "—",
                history.AveragePrice(ItemHistory.Month) is { } month ? KamasText.Of(_localizer, month) : "—",
                Ago.Of(_localizer, "PriceSeen", history.SeenAt, _sources.Prices.Now)),
            Days = [.. Enumerable.Range(0, ItemHistory.Month).Select(day => sold.GetValueOrDefault(today.AddDays(day + 1 - ItemHistory.Month)))],
            PerDay = perDay,
            DaysValue = days,
            IsOversupplied = days > OversuppliedAfterDays,
        };
    }

    private FarmingMonsterViewModel MonsterOf(MonsterForecast forecast, int rank, TimeSpan fight)
    {
        var culture = _localizer.Culture;
        var (least, most) = _levels.GetValueOrDefault(forecast.MonsterId);
        var places = _subAreas?.SubAreasOf(forecast.MonsterId) ?? [];
        var wasExpanded = Monsters.FirstOrDefault(row => row.MonsterId == forecast.MonsterId)?.IsExpanded == true;

        return new FarmingMonsterViewModel
        {
            MonsterId = forecast.MonsterId,
            Rank = rank.ToString(culture),
            Icon = _icons?.Monster(forecast.MonsterId),
            Name = Says().Monster(forecast.MonsterId),
            Levels = least == most ? _localizer.Format("ProfitLevel", least) : _localizer.Format("FarmingLevels", least, most),
            Place = places.Count switch
            {
                0 => "",
                1 => Says().SubAreaName(places[0]),
                _ => _localizer.Format("FarmingPlaceMore", Says().SubAreaName(places[0]), places.Count - 1),
            },
            Value = KamasText.Of(_localizer, forecast.Value),
            PerHour = forecast.PerHour(fight) is { } hour ? KamasText.Of(_localizer, hour) : "—",
            TopDrops = [.. forecast.Drops.Where(drop => drop.Chance > 0).Take(3).Select(drop => _icons?.Item(drop.ItemId))],
            Unpriced = forecast.Unpriced > 0 ? _localizer.Plural("FarmingUnpriced", forecast.Unpriced) : "",
            Drops = [.. forecast.Drops.Select(drop => DropOf(drop, forecast.Fights))],
            IsExpanded = wasExpanded,
        };
    }

    private FarmingDropViewModel DropOf(DropForecast drop, int fights)
    {
        var culture = _localizer.Culture;
        var inputs = Inputs();

        return new FarmingDropViewModel
        {
            ItemId = drop.ItemId,
            Icon = _icons?.Item(drop.ItemId),
            Name = Says().Item(drop.ItemId),
            Percent = (drop.Percent / 100).ToString("0.###%", culture),
            Chance = drop.Chance.ToString("0.###%", culture),
            Expected = KamasText.Count(culture, drop.Expected),
            Price = drop.UnitPrice is { } price ? KamasText.Of(_localizer, price) : "—",
            Value = drop.Value is { } value ? KamasText.Of(_localizer, value) : "—",
            Volume = VolumeOf(drop.ItemId, drop.Expected),
            Tip = drop.IsUnderThreshold
                ? _localizer.Format("FarmingUnderThresholdTip", drop.Drop.ProspectionThreshold, inputs.Prospecting)
                : _localizer.Format("FarmingDropTip", drop.Percent.ToString("0.###", culture), inputs.Prospecting, inputs.BonusPercent.ToString("0.#", culture), drop.Chance.ToString("0.###%", culture), fights.ToString("N0", culture), KamasText.Count(culture, drop.Expected))
                    + (drop.Drop.MaxPerFight > 0 ? "\n" + _localizer.Format("FarmingCapTip", drop.Drop.MaxPerFight) : ""),
            IsUnderThreshold = drop.IsUnderThreshold,
            IsUnpriced = drop.UnitPrice is null,
        };
    }

    private FarmingResourceViewModel ResourceOf(ResourceSource source, FarmingVolumeViewModel volume)
    {
        var culture = _localizer.Culture;

        return new FarmingResourceViewModel
        {
            ItemId = source.ItemId,
            Icon = _icons?.Item(source.ItemId),
            Name = Says().Item(source.ItemId),
            MonsterIcon = _icons?.Monster(source.MonsterId),
            Monster = Says().Monster(source.MonsterId),
            Chance = source.Drop.Chance.ToString("0.###%", culture),
            Expected = KamasText.Count(culture, source.Drop.Expected),
            Price = source.Drop.UnitPrice is { } price ? KamasText.Of(_localizer, price) : "—",
            Value = source.Drop.Value is { } value ? KamasText.Of(_localizer, value) : "—",
            Sources = _localizer.Plural("FarmingSources", source.Sources),
            Volume = volume,
            IsUnpriced = source.Drop.UnitPrice is null,
        };
    }

    private void RefreshCalibration(FarmingInputs inputs)
    {
        if (Character is not { } character || _sources?.Loot is not { } loot)
        {
            Calibration = [];

            return;
        }

        var culture = _localizer.Culture;

        Calibration = [.. LootCalibration.Of(loot.Of(character.Key), _drops!, inputs.BonusPercent, inputs.Grade)
            .Where(line => line.Observed > 0 || line.Predicted > 0)
            .Take(RowsShown)
            .Select(line => new CalibrationRowViewModel(
                _icons?.Monster(line.MonsterId),
                Says().Monster(line.MonsterId),
                _icons?.Item(line.ItemId),
                Says().Item(line.ItemId),
                line.Fights.ToString("N0", culture),
                KamasText.Count(culture, line.Observed),
                KamasText.Count(culture, line.Predicted),
                line.Predicted > 0 ? (line.Observed / line.Predicted).ToString("0.##", culture) : "—",
                line.Predicted > 0 ? Math.Abs((line.Observed / line.Predicted) - 1) > 0.5 : line.Observed > 0))];
    }

    private void RefreshIssues(IEnumerable<MonsterForecast> shown)
    {
        var prices = _sources!.Prices;
        var items = shown.SelectMany(forecast => forecast.Drops.Where(drop => drop.Chance > 0).Select(drop => drop.ItemId)).Distinct().ToList();
        var missing = items.Where(item => prices.SeenAt(item) is null).ToList();
        var stale = items.Where(prices.IsStale).ToList();
        var unknownSales = _sources.History is { } history ? items.Where(item => history.Of(item) is null).ToList() : [];

        // A trip reads each item's history right after its price (D600): an item lacking only its history is fetched too.
        _toFetch = [.. missing.Concat(stale).Concat(unknownSales).Distinct().Take(FetchedAtMost)];
        Issues = PriceIssues.Say(_localizer, missing.Count, stale.Count, unknownSales.Count);
    }

    private void RefreshFetch()
    {
        string? why = null;
        var can = !_fetching && _toFetch.Count > 0 && _sources!.Trips is { } trips && Character is { } character && trips.CanFetch(character.Key, out why);

        CanFetch = can;
        FetchTip = _sources!.Trips is null ? _localizer["ProfitFetchUnavailable"]
            : Character is null ? _localizer["ProfitFetchNoCharacter"]
            : _toFetch.Count == 0 ? _localizer["FarmingFetchNothing"]
            : can ? _localizer.Format("ProfitFetchTip", _toFetch.Count)
            : why ?? _localizer["ProfitFetchBlocked"];
    }

    [RelayCommand(CanExecute = nameof(CanFetch))]
    private async Task FetchPricesAsync()
    {
        if (_sources?.Trips is not { } trips || Character is not { } character)
            return;

        var items = _toFetch;

        _fetching = true;
        CanFetch = false;
        _toasts?.Show(new Toast(_localizer.Format("ProfitFetching", items.Count), Tone.Info));

        try
        {
            var fetched = await trips.FetchAsync(character.Key, [.. items], CancellationToken.None);

            _toasts?.Show(new Toast(_localizer.Format("ProfitFetched", fetched.Recorded, items.Count), fetched.Notes.Count > 0 ? Tone.Warning : Tone.Success));

            foreach (var note in fetched.Notes)
                _toasts?.Show(new Toast(note, Tone.Warning));
        }
        catch (InvalidOperationException exception)
        {
            _toasts?.Show(new Toast(exception.Message, Tone.Warning));
        }
        finally
        {
            _fetching = false;
        }

        _signature = "";
        Rank();
    }

    [RelayCommand]
    private void SortBy(FarmingSort sort)
    {
        // The same column again turns the order; another starts as a reader expects: the most first, names from A.
        IsAscending = Sort == sort ? !IsAscending : sort is FarmingSort.Name or FarmingSort.Level;
        Sort = sort;
        OnPropertyChanged(nameof(SortArrow));
        Rank();
    }

    [RelayCommand]
    private void SortResourcesBy(FarmingResourceSort sort)
    {
        // The same column again turns the order; another starts the most first.
        AreResourcesAscending = ResourceSort == sort && !AreResourcesAscending;
        ResourceSort = sort;
        Rank();
    }

    [RelayCommand]
    private void ShowTab(FarmingTab tab)
    {
        Tab = tab;
    }

    partial void OnProspectingTextChanged(string value)
    {
        Rank();
    }

    partial void OnBonusTextChanged(string value)
    {
        Rank();
    }

    partial void OnFightsTextChanged(string value)
    {
        Rank();
    }

    partial void OnMinLevelTextChanged(string value)
    {
        Rank();
    }

    partial void OnMaxLevelTextChanged(string value)
    {
        Rank();
    }

    partial void OnSearchChanged(string value)
    {
        Rank();
    }

    partial void OnOnlyProfileZonesChanged(bool value)
    {
        Rank();
    }

    partial void OnHideGuardiansChanged(bool value)
    {
        Rank();
    }

    partial void OnHideArchmonstersChanged(bool value)
    {
        Rank();
    }
}
