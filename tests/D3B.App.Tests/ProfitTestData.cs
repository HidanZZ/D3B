using D3B.App.ViewModels.Market;
using D3B.Bot.Characters;
using D3B.Bot.Fights;
using D3B.Bot.Market;
using D3B.Bot.Runtime;
using D3B.Bot.Tests;
using D3B.Bot.Tests.Smithmagic;
using D3B.Bot.Smithmagic;
using D3B.Data;
using D3B.Data.Characteristics;
using D3B.Data.Effects;
using D3B.Data.Icons;
using D3B.Data.Items;
using D3B.Data.Jobs;
using D3B.Data.Monsters;
using D3B.Data.Packs;
using D3B.Data.Recipes;
using D3B.Data.Tests;
using D3B.Data.Texts;
using D3B.Data.World;
using Microsoft.Extensions.Time.Testing;

namespace D3B.App.Tests;

/// <summary>
/// The craft and farming pages' world (D598): a headgear of the tailor crafted of wool, leather, a horn and a thread itself
/// crafted of wool and a feather, each priced by lots; five monsters in three sub-areas of two areas dropping them; a
/// character's fights won against gobballs; the jeweller's rings and amulets of levels 150 to 200 and a tailor's belt, the
/// craft page's batch (D602); their lines, the action, movement, vitality and strength runes and the objects listed of them,
/// the craft page's exos (D605).
/// </summary>
internal sealed class ProfitTestData : IDisposable
{
    public const int Headgear = 8_100;
    public const int Wool = 8_101;
    public const int Leather = 8_102;
    public const int Thread = 8_103;
    public const int Feather = 8_104;
    public const int Horn = 8_105;
    public const int Beak = 8_106;
    public const int RoyalRing = 8_107;
    public const int GloursRing = 8_108;
    public const int CracklerAmulet = 8_109;
    public const int SramAmulet = 8_110;
    public const int TofuRing = 8_111;
    public const int GobballAmulet = 8_112;
    public const int GobballBelt = 8_113;
    public const int ActionRune = 1_557;
    public const int MovementRune = 1_558;
    public const int VitalityRune = 1_523;
    public const int StrengthRune = 1_519;
    public const int ActionEffect = 111;
    public const int StrengthEffect = 118;
    public const int VitalityEffect = 125;
    public const int MovementEffect = 128;
    public const int Amulet = 1;
    public const int Ring = 9;
    public const int Belt = 10;
    public const int Jeweller = 16;
    public const int Tailor = 27;
    public const int Gobball = 2_001;
    public const int RoyalGobball = 2_002;
    public const int Piwi = 2_003;
    public const int Tofu = 2_004;
    public const int BlackGobbly = 2_005;
    public const int ArchGobball = 2_006;
    public const int Pastures = 441;
    public const int PiwiPlain = 442;
    public const int AstrubForest = 443;
    private const int IconSize = 8;

    private static readonly (int Id, string French, string English, string Spanish)[] _names =
    [
        (101, "Amakna", "Amakna", "Amakna"),
        (102, "Astrub", "Astrub", "Astrub"),
        (141, "Pâturages des Bouftous", "Gobball Pastures", "Pastos de Jalatós"),
        (142, "Plaine des Pious", "Piwi Plain", "Llanura de Píos"),
        (143, "Forêt d'Astrub", "Astrub Forest", "Bosque de Astrub"),
        (216, "Bijoutier", "Jeweller", "Joyero"),
        (227, "Tailleur", "Tailor", "Sastre"),
        (300, "Coiffe du Bouftou", "Gobball Headgear", "Gorro de Jalató"),
        (301, "Laine de Bouftou", "Gobball Wool", "Lana de Jalató"),
        (302, "Cuir de Bouftou", "Gobball Leather", "Cuero de Jalató"),
        (303, "Fil de Laine", "Wool Thread", "Hilo de Lana"),
        (304, "Plume de Piou", "Piwi Feather", "Pluma de Pío"),
        (305, "Corne de Bouftou", "Gobball Horn", "Cuerno de Jalató"),
        (306, "Bec de Tofu", "Tofu Beak", "Pico de Tofu"),
        (307, "Anneau du Bouftou Royal", "Royal Gobball Ring", "Anillo del Jalató Real"),
        (308, "Anneau Glours", "Glours Ring", "Anillo Glours"),
        (309, "Amulette du Craqueleur", "Crackler Amulet", "Amuleto del Crujidor"),
        (310, "Amulette Sram", "Sram Amulet", "Amuleto Sram"),
        (311, "Anneau Tofu", "Tofu Ring", "Anillo Tofu"),
        (312, "Amulette du Bouftou", "Gobball Amulet", "Amuleto de Jalató"),
        (313, "Ceinture du Bouftou", "Gobball Belt", "Cinturón de Jalató"),
        (314, "Rune Pa", "Ap Rune", "Runa PA"),
        (315, "Rune Pme", "Mp Rune", "Runa PM"),
        (316, "Rune Vi", "Vi Rune", "Runa Vi"),
        (317, "Rune Fo", "Str Rune", "Runa Fu"),
        (401, "Bouftou", "Gobball", "Jalató"),
        (402, "Bouftou Royal", "Royal Gobball", "Jalató Real"),
        (403, "Piou Bleu", "Blue Piwi", "Pío Azul"),
        (404, "Tofu", "Tofu", "Tofu"),
        (405, "Bouftou Noir", "Black Gobbly", "Jalató Negro"),
        (406, "Bouftonix", "Gobbalix", "Jalatónix"),
        (701, "Vitalité", "Vitality", "Vitalidad"),
        (703, "PM", "MP", "PM"),
        (704, "PA", "AP", "PA"),
        (705, "Force", "Strength", "Fuerza"),
        (2_001, "Amulette", "Amulet", "Amuleto"),
        (2_009, "Anneau", "Ring", "Anillo"),
        (2_010, "Ceinture", "Belt", "Cinturón"),
        (2_015, "Ressources diverses", "Miscellaneous resources", "Recursos varios"),
        (2_078, "Rune de forgemagie", "Smithmagic rune", "Runa de forjamagia"),
    ];

    private static readonly string[] _keywords = ["actionPoints", "strength", "vitality", "movementPoints"];

    private readonly TemporaryDirectory _directory = new();
    private readonly GamePack _pack;

    public GameTables Tables { get; }

    public GameTexts Texts { get; }

    public GameWorld World { get; }

    public TestItemPrices Prices { get; } = new();

    public ItemHistories History { get; } = new(new ItemPrices());

    public ItemListings Listings { get; } = new(new ItemPrices());

    public ExoRuns ExoRuns { get; } = new();

    public TestLotPrices Lots { get; } = new();

    public TestPriceTrips Trips { get; } = new();

    public TestLootHistory Loot { get; } = new();

    public RecipeCatalog Recipes { get; } = new([
        new Recipe(Headgear, Tailor, 20, [new Ingredient(Wool, 4), new Ingredient(Leather, 2), new Ingredient(Thread, 3), new Ingredient(Horn, 1)]),
        new Recipe(Thread, Tailor, 5, [new Ingredient(Wool, 2), new Ingredient(Feather, 1)]),
        new Recipe(RoyalRing, Jeweller, 195, [new Ingredient(Wool, 10), new Ingredient(Horn, 2)]),
        new Recipe(GloursRing, Jeweller, 190, [new Ingredient(Leather, 3)]),
        new Recipe(CracklerAmulet, Jeweller, 200, [new Ingredient(Thread, 5), new Ingredient(Feather, 10)]),
        new Recipe(SramAmulet, Jeweller, 192, [new Ingredient(Leather, 1)]),
        new Recipe(TofuRing, Jeweller, 198, [new Ingredient(Beak, 2), new Ingredient(Wool, 1)]),
        new Recipe(GobballAmulet, Jeweller, 150, [new Ingredient(Wool, 1)]),
        new Recipe(GobballBelt, Tailor, 195, [new Ingredient(Wool, 2)]),
    ]);

    public MonsterDropCatalog Drops { get; } = new([
        new MonsterDrop(Gobball, Wool, [30, 32, 34, 36, 38], 0, 0, false),
        new MonsterDrop(Gobball, Leather, [8, 9, 10, 11, 12], 0, 0, false),
        new MonsterDrop(Gobball, Horn, [1, 1.2, 1.4, 1.6, 1.8], 100, 1, true),
        new MonsterDrop(RoyalGobball, Wool, [80], 0, 0, false),
        new MonsterDrop(RoyalGobball, Horn, [20], 200, 1, false),
        new MonsterDrop(Piwi, Feather, [40, 42, 44, 46, 48], 0, 0, false),
        new MonsterDrop(Tofu, Beak, [25, 27, 29, 31, 33], 0, 0, false),
        new MonsterDrop(BlackGobbly, Wool, [45, 47, 49, 51, 53], 0, 0, false),
        new MonsterDrop(BlackGobbly, Leather, [15, 16, 17, 18, 19], 0, 0, false),
        new MonsterDrop(ArchGobball, Wool, [90], 0, 0, false),
    ]);

    public SubAreaMonsters SubAreaMonsters { get; } = new(new Dictionary<int, IReadOnlyList<int>>
    {
        [Pastures] = [Gobball, RoyalGobball, BlackGobbly, ArchGobball],
        [PiwiPlain] = [Piwi, Tofu],
        [AstrubForest] = [Gobball, Tofu],
    });

    public ProfitTestData()
    {
        var path = _directory.Combine("profit.pack");
        var info = new PackInfo { ClientVersion = TestInstall.Version, Fingerprint = "0123456789abcdef", ExtractorVersion = "0.0.0-test" };
        (int Id, ushort Type, byte Level)[] items =
        [
            (Headgear, 15, 20), (Wool, 15, 20), (Leather, 15, 20), (Thread, 15, 20), (Feather, 15, 20), (Horn, 15, 20), (Beak, 15, 20),
            (RoyalRing, Ring, 195), (GloursRing, Ring, 190), (CracklerAmulet, Amulet, 200), (SramAmulet, Amulet, 192), (TofuRing, Ring, 198),
            (GobballAmulet, Amulet, 150), (GobballBelt, Belt, 195),
            (ActionRune, RuneCatalog.RuneTypeId, 1), (MovementRune, RuneCatalog.RuneTypeId, 1), (VitalityRune, RuneCatalog.RuneTypeId, 1), (StrengthRune, RuneCatalog.RuneTypeId, 1),
        ];
        // The catalog goes by id, the runes' below the items': each keeps its name and hue by its place above.
        var byId = items.Select((item, index) => (item.Id, item.Type, item.Level, Index: index)).OrderBy(item => item.Id).ToArray();
        int[] itemIds = [.. byId.Select(item => item.Id)];
        int[] monsterLooks = [1, 2, 3, 4, 5];

        using (var stream = File.Create(path))
        using (var writer = new PackWriter(stream, info, 3))
        {
            writer.Add(TextTable.EntryName(TextLanguages.French), new TextTable(TextLanguages.French, [.. _names.Select(name => name.Id)], [.. _names.Select(name => name.French)]));
            writer.Add(TextTable.EntryName(TextLanguages.English), new TextTable(TextLanguages.English, [.. _names.Select(name => name.Id)], [.. _names.Select(name => name.English)]));
            writer.Add(TextTable.EntryName(TextLanguages.Spanish), new TextTable(TextLanguages.Spanish, [.. _names.Select(name => name.Id)], [.. _names.Select(name => name.Spanish)]));
            writer.Add(ItemCatalog.EntryName, new ItemCatalog(byId.Select(item => new Item(item.Id, 300 + item.Index, item.Type, item.Level, 1, item.Id)).ToArray(), new[] { new ItemType(Amulet, 2_001, 168, 0), new ItemType(Ring, 2_009, 168, 0), new ItemType(Belt, 2_010, 164, 0), new ItemType(15, 2_015, 9, 2), new ItemType(RuneCatalog.RuneTypeId, 2_078, 9, 2) }));
            writer.Add(EffectCatalog.EntryName, new EffectCatalog(new Effect[]
            {
                new(ActionEffect, 0, 1, '+', 0, -1, 1, 0, 100, 0, EffectProperties.None),
                new(StrengthEffect, 0, 10, '+', 0, -1, 1, 0, 1, 0, EffectProperties.None),
                new(VitalityEffect, 0, 11, '+', 0, -1, 1, 0, 0.2f, 0, EffectProperties.None),
                new(MovementEffect, 0, 23, '+', 0, -1, 1, 0, 90, 0, EffectProperties.None),
            }));
            writer.Add(ItemEffectCatalog.EntryName, ItemEffects());
            writer.Add(CharacteristicCatalog.EntryName, new CharacteristicCatalog(
                new Characteristic[] { new(1, 704, 1, 1, Characteristic.NoFormula, true, false), new(10, 705, 1, 2, Characteristic.NoFormula, true, true), new(11, 701, 1, 3, Characteristic.NoFormula, true, true), new(23, 703, 1, 4, Characteristic.NoFormula, true, false) },
                _keywords,
                ReadOnlyMemory<int>.Empty,
                ReadOnlyMemory<string>.Empty));
            writer.Add(ForgemagusCatalog.EntryName, new ForgemagusCatalog(new[] { new ForgemagusType(Amulet, 169), new ForgemagusType(Ring, 168), new ForgemagusType(Belt, 165) }));
            writer.Add(JobCatalog.EntryName, new JobCatalog(new[] { new Job(Job.Base, 200, Job.NoIcon), new Job(Jeweller, 216, Job.NoIcon), new Job(Tailor, 227, Job.NoIcon) }, Array.Empty<Skill>()));
            writer.Add(MonsterCatalog.EntryName, new MonsterCatalog(
                new[]
                {
                    new Monster { Id = Gobball, NameId = 401, GfxId = 1, FirstGrade = 0, GradeCount = 5 },
                    new Monster { Id = RoyalGobball, NameId = 402, GfxId = 2, FirstGrade = 5, GradeCount = 1 },
                    new Monster { Id = Piwi, NameId = 403, GfxId = 3, FirstGrade = 6, GradeCount = 5 },
                    new Monster { Id = Tofu, NameId = 404, GfxId = 4, FirstGrade = 11, GradeCount = 5 },
                    new Monster { Id = BlackGobbly, NameId = 405, GfxId = 5, FirstGrade = 16, GradeCount = 5 },
                    new Monster { Id = ArchGobball, NameId = 406, GfxId = 1, FirstGrade = 21, GradeCount = 1, Properties = MonsterProperties.IsMiniBoss },
                },
                Grades(1, 5).Concat(Grades(50, 1)).Concat(Grades(1, 5)).Concat(Grades(4, 5)).Concat(Grades(30, 5)).Concat(Grades(20, 1)).ToArray(),
                ReadOnlyMemory<MonsterSpell>.Empty,
                ReadOnlyMemory<byte>.Empty,
                ReadOnlyMemory<MonsterRatio>.Empty,
                ReadOnlyMemory<MonsterRace>.Empty,
                ReadOnlyMemory<MonsterRace>.Empty));
            writer.Add(IconCatalog.EntryName, new IconCatalog(
                new IconTable(IconSize, itemIds, (byte[])[.. byId.SelectMany(item => Square(item.Index))]),
                new IconTable(IconSize, Array.Empty<int>(), Array.Empty<byte>()),
                new IconTable(IconSize, Array.Empty<int>(), Array.Empty<byte>()),
                new IconTable(IconSize, monsterLooks, (byte[])[.. monsterLooks.SelectMany(look => Square(look + 3))]),
                new IconTable(IconSize, Array.Empty<int>(), Array.Empty<byte>()),
                new IconTable(IconSize, new[] { (int)GameGlyph.Kamas }, Square(7, white: true))));
            writer.Add(WorldAtlas.EntryName, new WorldAtlas(
                ReadOnlyMemory<MapPosition>.Empty,
                new SubArea[] { new(Pastures, 141, 1, 10, SubArea.NoZaap, true, 0, 0, 0, 0), new(PiwiPlain, 142, 1, 5, SubArea.NoZaap, true, 0, 0, 0, 0), new(AstrubForest, 143, 2, 10, SubArea.NoZaap, true, 0, 0, 0, 0) },
                new Area[] { new(1, 101, 0), new(2, 102, 0) },
                ReadOnlyMemory<Waypoint>.Empty,
                ReadOnlyMemory<int>.Empty,
                ReadOnlyMemory<int>.Empty));
            writer.Complete();
        }

        _pack = GamePack.Open(path);
        Tables = new GameTables(_pack);
        Texts = new GameTexts(_pack);
        World = new GameWorld(_pack);
    }

    /// <summary>The headgear's ingredients priced by lots, seen an hour ago, the horn three days ago, the headgear itself.</summary>
    public void PriceTheCraft(DateTimeOffset now)
    {
        var hour = now.AddHours(-1);

        Price(Wool, hour, new LotPrice(1, 30), new LotPrice(10, 250), new LotPrice(100, 2_300));
        Price(Leather, hour, new LotPrice(1, 210), new LotPrice(10, 1_900));
        Price(Thread, hour, new LotPrice(1, 140), new LotPrice(10, 1_300));
        Price(Feather, hour, new LotPrice(1, 25), new LotPrice(10, 200));
        Price(Horn, now.AddDays(-3), new LotPrice(1, 640));
        Price(Headgear, hour, new LotPrice(1, 2_900));
    }

    /// <summary>The batch's items priced now: every ring and amulet but the Sram amulet, whose price is unknown, and the belt.</summary>
    public void PriceTheBatch(DateTimeOffset now)
    {
        Price(RoyalRing, now, new LotPrice(1, 2_000));
        Price(GloursRing, now, new LotPrice(1, 600));
        Price(CracklerAmulet, now, new LotPrice(1, 3_000));
        Price(TofuRing, now, new LotPrice(1, 1_500));
        Price(GobballAmulet, now, new LotPrice(1, 90));
        Price(GobballBelt, now, new LotPrice(1, 400));
    }

    /// <summary>
    /// The batch's sales read now (D600), as <see cref="SellTheResources"/> sells: a day's quantity each of the last 30 days and
    /// an hour's each of the last three hours; no history of the Sram amulet.
    /// </summary>
    public void SellTheBatch(DateTimeOffset now)
    {
        History.Remember(0, Sales(RoyalRing, now, 2, 1));
        History.Remember(0, Sales(GloursRing, now, 10, 2));
        History.Remember(0, Sales(CracklerAmulet, now, 1, 0));
        History.Remember(0, Sales(TofuRing, now, 5, 1));
    }

    /// <summary>
    /// The marketplace's sales read now (D600): 590 wools and one leather each of the last 30 days, today's sold by an hour
    /// ago, and 200 wools in each of the last three hours; tofu beaks never sold; no history of the feather.
    /// </summary>
    public void SellTheResources(DateTimeOffset now)
    {
        History.Remember(0, Sales(Wool, now, 590, 200));
        History.Remember(0, Sales(Leather, now, 1, 0));
        History.Remember(0, new ItemHistory(Beak, now, [], []));
    }

    /// <summary>The runes priced now: the action rune 40,000, the movement rune 25,000, the vitality rune 30 and the strength rune 20.</summary>
    public void PriceTheRunes(DateTimeOffset now)
    {
        Price(ActionRune, now, new LotPrice(1, 40_000));
        Price(MovementRune, now, new LotPrice(1, 25_000));
        Price(VitalityRune, now, new LotPrice(1, 30));
        Price(StrengthRune, now, new LotPrice(1, 20));
    }

    /// <summary>
    /// The objects listed of the rings and amulets now (D605): the royal ring's action and movement exos, an overmage of
    /// vitality, a whole base and a poor one; the Glours ring's action exo and base; the Crackler amulet's action exo and base;
    /// the Tofu ring's base alone; the Gobball amulet's action exo and base; the Sram amulet and the belt never listed.
    /// </summary>
    public void ListTheExos(DateTimeOffset now)
    {
        List(RoyalRing, now, (1, 9_000_000, [(VitalityEffect, 340), (StrengthEffect, 55), (ActionEffect, 1)]), (2, 6_000_000, [(VitalityEffect, 330), (StrengthEffect, 50), (MovementEffect, 1)]), (3, 4_000_000, [(VitalityEffect, 380), (StrengthEffect, 50)]), (4, 3_000_000, [(VitalityEffect, 350), (StrengthEffect, 60)]), (5, 1_500_000, [(VitalityEffect, 310), (StrengthEffect, 42)]));
        List(GloursRing, now, (6, 5_000_000, [(VitalityEffect, 290), (MovementEffect, 1), (ActionEffect, 1)]), (7, 4_000_000, [(VitalityEffect, 300), (MovementEffect, 1)]));
        List(CracklerAmulet, now, (8, 12_000_000, [(VitalityEffect, 390), (StrengthEffect, 75), (ActionEffect, 1)]), (9, 5_000_000, [(VitalityEffect, 400), (StrengthEffect, 80)]));
        List(TofuRing, now, (10, 800_000, [(VitalityEffect, 250), (StrengthEffect, 40)]));
        List(GobballAmulet, now, (11, 500_000, [(VitalityEffect, 140), (ActionEffect, 1)]), (12, 100_000, [(VitalityEffect, 150)]));
    }

    /// <summary>Sets an item's lots, and its cheapest price of one as the marketplace's observer would.</summary>
    public void Price(int item, DateTimeOffset seen, params LotPrice[] lots)
    {
        Lots.Set(item, lots, seen);
        Prices.Set(item, lots.Min(lot => (lot.Price + lot.Size - 1) / lot.Size), seen);
    }

    public ProfitSources Sources(FakeTimeProvider time, Bots? bots = null)
    {
        return new ProfitSources
        {
            Tables = Tables,
            Prices = new PriceBook(Prices, Lots, time, History, Listings),
            History = History,
            Listings = Listings,
            ExoRuns = ExoRuns,
            Recipes = Recipes,
            Drops = Drops,
            SubAreaMonsters = SubAreaMonsters,
            Texts = Texts,
            World = World,
            Trips = Trips,
            Loot = Loot,
            Bots = bots,
            Time = time,
        };
    }

    public void Dispose()
    {
        _pack.Dispose();
        _directory.Dispose();
    }

    // A history read now: each of the 29 days before today sold at 23:00, today an hour ago; the last three hours each sold.
    private static ItemHistory Sales(int item, DateTimeOffset now, int daily, int hourly)
    {
        var today = new DateTimeOffset(now.UtcDateTime.Date, TimeSpan.Zero);
        var days = Enumerable.Range(0, ItemHistory.Month).Select(day => new MarketSale(day < ItemHistory.Month - 1 ? today.AddDays(day + 1 - ItemHistory.Month).AddHours(23) : now.AddHours(-1), 30, daily));
        var hours = hourly > 0 ? Enumerable.Range(1, 3).Select(hour => new MarketSale(now.AddHours(-hour), 30, hourly)) : [];

        return new ItemHistory(item, now, [.. hours.Reverse()], [.. days]);
    }

    // The rings', amulets' and belt's lines, and each rune's bonus.
    private static ItemEffectCatalog ItemEffects()
    {
        (int Item, (int Effect, int Least, int Most)[] Effects)[] items =
        [
            (StrengthRune, [(StrengthEffect, 1, 0)]),
            (VitalityRune, [(VitalityEffect, 5, 0)]),
            (ActionRune, [(ActionEffect, 1, 0)]),
            (MovementRune, [(MovementEffect, 1, 0)]),
            (RoyalRing, [(VitalityEffect, 300, 350), (StrengthEffect, 40, 60)]),
            (GloursRing, [(VitalityEffect, 250, 300), (MovementEffect, 0, 1)]),
            (CracklerAmulet, [(VitalityEffect, 350, 400), (StrengthEffect, 50, 80)]),
            (SramAmulet, [(VitalityEffect, 200, 250)]),
            (TofuRing, [(VitalityEffect, 200, 250), (StrengthEffect, 30, 40)]),
            (GobballAmulet, [(VitalityEffect, 100, 150)]),
            (GobballBelt, [(VitalityEffect, 300, 350)]),
        ];
        var lists = new List<ItemEffectList>();
        var effects = new List<ItemEffect>();

        foreach (var (item, possible) in items.OrderBy(entry => entry.Item))
        {
            lists.Add(new ItemEffectList { ItemId = item, FirstEffect = effects.Count, EffectCount = (byte)possible.Length });
            effects.AddRange(possible.Select(effect => new ItemEffect { EffectId = effect.Effect, DiceNum = effect.Least, DiceSide = effect.Most }));
        }

        return new ItemEffectCatalog(lists.ToArray(), effects.ToArray());
    }

    private void List(int item, DateTimeOffset now, params (int Uid, long Price, (int Effect, int Value)[] Effects)[] objects)
    {
        Listings.Remember(0, new ItemListing(item, now, [.. objects.Select(listed => new ListedObject(listed.Uid, listed.Price, [.. listed.Effects.Select(effect => new ListedEffect(effect.Effect, effect.Value))]))]));
    }

    private static IEnumerable<MonsterGrade> Grades(int first, int count)
    {
        return Enumerable.Range(0, count).Select(grade => new MonsterGrade { Grade = (byte)(grade + 1), Level = (ushort)(first + grade) });
    }

    private static byte[] Square(int hue, bool white = false)
    {
        (byte Red, byte Green, byte Blue)[] hues = [(0xC8, 0x9A, 0x3E), (0xE8, 0xE0, 0xC8), (0x9C, 0x5B, 0x2E), (0xD6, 0xC8, 0x9A), (0x5B, 0x8D, 0xD6), (0xB8, 0xB0, 0xA0), (0xE0, 0x8A, 0x3A), (0x8B, 0xC3, 0x4A), (0x6A, 0x5B, 0xD6), (0xC8, 0x6A, 0x3E)];
        var (red, green, blue) = white ? ((byte)0xFF, (byte)0xFF, (byte)0xFF) : hues[hue % hues.Length];
        var pixels = new byte[IconSize * IconSize * 4];

        for (var at = 0; at < pixels.Length; at += 4)
        {
            var x = at / 4 % IconSize;
            var y = at / 4 / IconSize;

            // A rounded square, its corners left clear.
            if ((x is 0 or IconSize - 1) && (y is 0 or IconSize - 1))
                continue;

            (pixels[at], pixels[at + 1], pixels[at + 2], pixels[at + 3]) = (red, green, blue, 255);
        }

        return pixels;
    }

    internal sealed class TestLotPrices : IItemLotPrices
    {
        private readonly Dictionary<int, (IReadOnlyList<LotPrice> Lots, DateTimeOffset Seen)> _lots = [];

        public void Set(int item, IReadOnlyList<LotPrice> lots, DateTimeOffset seen)
        {
            _lots[item] = (lots, seen);
        }

        public IReadOnlyList<LotPrice>? LotsOf(int itemId)
        {
            return _lots.TryGetValue(itemId, out var known) ? known.Lots : null;
        }

        public DateTimeOffset? SeenAt(int itemId)
        {
            return _lots.TryGetValue(itemId, out var known) ? known.Seen : null;
        }
    }

    internal sealed class TestPriceTrips : IItemPriceTrips
    {
        public List<(IReadOnlyCollection<int> Items, ItemFetchMode Mode)> Asked { get; } = [];

        public string? Block { get; set; }

        public IReadOnlyList<MarketStopSkip> Skipped { get; set; } = [];

        public IReadOnlyList<int> Unsold { get; set; } = [];

        // The trip goes until the test lets it come back, if it holds it.
        public Task? Back { get; set; }

        // How long an item takes at the bots' pace: the normal pace's, two requests of 60 ms and 0.5 s each (D604).
        public TimeSpan PerItem { get; set; } = TimeSpan.FromSeconds(1.12);

        // The token of the last trip asked, which ends its reading.
        public CancellationToken Stop { get; private set; }

        public bool CanFetch(CharacterKey character, out string? whyNot)
        {
            whyNot = Block;

            return Block is null;
        }

        public TimeSpan DurationOf(int itemCount)
        {
            return itemCount * PerItem;
        }

        public async Task<ItemPriceFetch> FetchAsync(CharacterKey character, IReadOnlyCollection<int> itemIds, ItemFetchMode mode, CancellationToken cancellationToken)
        {
            var read = itemIds.Count - Unsold.Count - Skipped.Sum(skip => skip.Items);

            Asked.Add((itemIds, mode));
            Stop = cancellationToken;

            if (Back is { } back)
                await back;

            return new ItemPriceFetch(read, read, Skipped, Unsold);
        }
    }

    internal sealed class TestLootHistory : ILootHistory
    {
        private readonly List<(CharacterKey Character, LootRecord Record)> _records = [];

        public event EventHandler<CharacterKey>? Recorded;

        public void Add(CharacterKey character, LootRecord record)
        {
            _records.Add((character, record));
            Recorded?.Invoke(this, character);
        }

        public IReadOnlyList<LootRecord> Of(CharacterKey character)
        {
            return [.. _records.Where(record => record.Character == character).Select(record => record.Record)];
        }
    }
}
