using System.Collections.Frozen;
using D3B.Bot.Characters;
using D3B.Bot.Interactives;
using D3B.Bot.Network;
using D3B.Bot.Runtime;
using D3B.Bot.Tests.Network;
using D3B.Data;
using D3B.Data.Banks;
using D3B.Data.Breeds;
using D3B.Data.Challenges;
using D3B.Data.Characteristics;
using Characteristic = D3B.Data.Characteristics.Characteristic;
using D3B.Data.Dungeons;
using D3B.Data.Effects;
using D3B.Data.Hints;
using D3B.Data.Icons;
using D3B.Data.Interactives;
using D3B.Data.Items;
using D3B.Data.Jobs;
using D3B.Data.Maps;
using D3B.Data.Monsters;
using D3B.Data.Packs;
using D3B.Data.Spells;
using D3B.Data.Tests;
using D3B.Data.World;
using D3B.Engine.Maps;
using D3B.Engine.Criteria;
using D3B.Engine.World;
using D3B.Network.Relay;
using D3B.Protocol.Game;
using D3B.Protocol.Translation;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Testing;
using Microsoft.Extensions.Time.Testing;

namespace D3B.Bot.Tests.Runtime;

/// <summary>
/// A host's bots as a test plays them: a pack holding five maps, the world between them and a bank, every cell walkable
/// but those a test blocks on the first, the bots observing the game connections a test drives, and a clock the test moves.
/// </summary>
/// <remarks>
/// The world: <see cref="NorthMapId"/> is north of <see cref="MapId"/>, by a scroll each way, and by a map action from
/// <see cref="NorthActionCell"/>; a map action from <see cref="ActionCell"/> leads to <see cref="EastMapId"/>, whose west
/// edge scrolls back; the door <see cref="DoorElementId"/> leads to <see cref="InsideMapId"/> and to
/// <see cref="OtherInsideMapId"/>, both at <see cref="MapId"/>'s coordinates, as the bank of Astrub's leads to its inside
/// and to another; a map action from <see cref="OtherActionCell"/> leads out of the other. Every cell of a map's edge
/// leaves it straight across. On <see cref="MapId"/>, the server lists the door and a tree, <see cref="TreeElementId"/>,
/// as the bank of Astrub's map and a map near it list them in the captures. The pack's bank stands in front of
/// <see cref="MapId"/>; its banker, <see cref="BankerNpcId"/>, stands in <see cref="InsideMapId"/> beside an NPC who is
/// none, and the other inside holds no NPC. A character teleports from the three maps outside; <see cref="EastMapId"/>
/// holds a zaap, as Astrub's does, and so do <see cref="NorthMapId"/> and <see cref="MapId"/>; the atlas lists them, an unactivated one in
/// <see cref="InsideMapId"/> and one on <see cref="AwayZaapMapId"/>, which the graph does not hold; <see cref="HavenBagMapId"/>, which the pack lacks, is a haven bag. Every map is of
/// <see cref="SubAreaId"/>, which lists <see cref="Ash"/>, which the tree's skill gathers, and <see cref="Chestnut"/>,
/// which a lumberjack gathers from level 20. The pack's fight data holds one spell, <see cref="BlowSpellId"/>, an earth blow
/// of 10 to 12 on an enemy for 3 AP at a range of 1 to 4, spell 0's punch, a sword, <see cref="SwordItemId"/>, striking
/// earth 20 to 25 for 3 AP once a turn, the universal capture net's taming spell, <see cref="TamingSpellId"/>, 1 AP at a range
/// of 1 to 7 once a fight, and the two effects of the tactics' tests; no breed or state. The pack's hints place a runes'
/// marketplace on <see cref="EastMapId"/>, whose bush a test may list as it (D621), a resources' marketplace there too, whose
/// stall a test may list as it (D624), and a smithmagic workshop there, whose bush a test may list as offering the amulets'
/// smithmagic skill (D623); a consumables' marketplace on <see cref="MapId"/>, in front of the door to the insides, and an
/// equipment's and a cosmetics' on <see cref="NorthMapId"/>, which a test may list on the map or one door away (D626).
/// </remarks>
internal sealed class TestPlay : IAsyncDisposable
{
    public const long MapId = 191_104_002;
    public const long NorthMapId = 191_104_000;
    public const long EastMapId = 191_105_026;
    public const long InsideMapId = 192_415_750;
    public const long OtherInsideMapId = 192_677_890;
    public const long HavenBagMapId = 162_791_424;
    public const long AwayZaapMapId = 88_212_481;
    public const long ShutMapId = 191_103_490;
    public const int EastZaapId = 1;
    public const int NorthZaapId = 2;
    public const int InsideZaapId = 3;
    public const int AwayZaapId = 4;
    public const int MapZaapId = 5;
    public const int OtherActionCell = 400;
    public const int LedgeFloor = -100;
    public const int StairCell = 500;
    public const int EastOtherZoneActionCell = 100;
    public const int BankerNpcId = 520;
    public const int BankerActorId = -20_001;
    public const int ChestReplyId = 64_361;
    public const int OtherReplyId = 64_362;
    public const int WayNpcId = 1_088;
    public const int WayActorId = -20_000;
    public const int WayReplyId = 36_979;
    public const int WayLastReplyId = 36_977;
    public const int StayReplyId = 36_978;
    public const int ActionCell = 409;
    public const int NorthActionCell = 200;
    public const int TreeElementId = 514_662;
    public const int TreeCell = 176;
    public const int TreeGfxId = 650;
    public const int TreeSkillId = 40;
    public const int TreeInstanceId = 19_146;
    public const int Lumberjack = 2;
    public const int WoodType = 38;
    public const int Ash = 303;
    public const int Chestnut = 473;
    public const int Bread = 468;
    public const int WheatBag = 7_941;
    public const int Loaf = 1_737;
    public const int ClassPotion = 16_147;
    public const int Weightless = 10_967;
    public const int QuestObject = 13_052;
    public const int QuestType = 148;
    public const int Amulet = 2_478;

    // A cosmetic shield, of a type no marketplace D3B saw open lists (D626).
    public const int CosmeticShield = 31_100;
    public const int CosmeticType = 248;
    public const int AshIconId = 38_017;
    public const int ChestnutIconId = 38_086;
    public const int LumberjackIconId = 1;
    public const int ChestnutSkillId = 39;
    public const int DoorElementId = 515_308;
    public const int DoorCell = 288;
    public const int DoorGfxId = 3_518;
    public const int DoorInstanceId = 23_074;
    public const int NeighboursElementId = 514_594;
    public const int NeighboursElementCell = 435;
    public const int BushElementId = 514_701;
    public const int BushGfxId = 7_001;
    public const int ChestElementId = 514_702;
    public const int ChestGfxId = 7_002;
    public const int MarketplaceInstanceId = 1_012;
    public const int StallElementId = 514_703;
    public const int StallCell = 302;
    public const int StallInstanceId = 1_013;
    public const int SubAreaId = 440;
    public const long AccountId = 7;
    public const uint TeleportFlag = 1 << 3;
    public const long CharacterId = 70_001;
    public const int BlowSpellId = 100;
    public const int ZombieChallenge = 1;
    public const int VersatileChallenge = 6;
    public const int PrudentChallenge = 40;
    public const int BlowLevelId = 1_100;

    // The universal capture net's taming spell and its level, as the client 3.7.14.18 holds them (D533), and a wild Muldo.
    public const int TamingSpellId = 32_260;
    public const int TamingLevelId = 84_805;
    public const int MuldoId = 4_434;
    public const short MuldoRace = 155;

    // The soul capture and its level, as the client 3.7.14.18 holds them (D533): 4 AP on the caster itself, every 3 rounds,
    // only in state 2768, which a soul stone worn gives as the fight starts.
    public const int SoulLevelId = 1_413;
    public const int SoulStoneState = 2_768;

    // An archmonster, flagged a mini-boss as the client's are (D565), its grade at level 12.
    public const int ArchmonsterId = 4_500;
    public const int SwordItemId = 6_751;

    // The one monster of the world, living in its sub-area, its grades from level 10 to 14.
    public const int LarvaId = 489;

    // The world's dungeon, as client 3.7.14.18 numbers Champs': its keeper the NPC who is no banker, in the inside, its rooms
    // the other inside, then the map north, a map action and a scroll apart, its boss the Muldo; its key and the keyring, and the
    // keeper's replies as measured (D520, D522). A second dungeon of the same door asks a level no character has; a third of the same door, whose
    // room is the map east and whose sub-area is the world's, so that the first map is the map its boss's win leads to, asks
    // none; and a fourth, an expedition with no key, has its door on the zaap's map the graph does not hold.
    public const int DungeonId = 1;
    public const int HighDungeonId = 2;
    public const int OtherDungeonId = 3;
    public const int FarDungeonId = 4;
    public const int DungeonKeyId = 1_568;
    public const int KeyringId = 10_207;
    public const int KeyReplyId = 2_802;
    public const int KeyringReplyId = 6_615;
    public const int ConfirmReplyId = 20_904;
    public const int DungeonExitReplyId = 15_920;

    // The Nowel gifts' distribution, whose use grants alteration 423 for an hour, as client 3.7.14.18 and the owner's captures have it (D646).
    public const int NowelBoostId = 29_469;
    public const int NowelAlteration = 423;

    // Smithmagic's item and runes, as client 3.7.14.18 numbers them (D617): an amulet rolling 16 to 20 vitality and chance and
    // 0 to 1 MP, then the vitality's, chance's and MP's runes, and the AP's, which no line of the amulet's raises.
    public const int AmuletId = 8_253;
    public const int AmuletType = 1;
    public const int RuneType = 78;
    public const int VitalityRuneId = 1_523;
    public const int PaVitalityRuneId = 1_548;
    public const int RaVitalityRuneId = 1_554;
    public const int ChanceRuneId = 1_525;
    public const int PaChanceRuneId = 1_550;
    public const int RaChanceRuneId = 1_556;
    public const int MovementRuneId = 1_558;
    public const int ActionRuneId = 1_557;
    public const int VitalityEffect = 125;
    public const int ChanceEffect = 123;
    public const int MovementEffect = 128;
    public const int ActionEffect = 111;

    // A ring of ten lines, as the Anneau du Meulou rolls them in client 3.7.14.18, each line's normal rune with it (D617).
    public const int RingId = 9_000;
    public const int RingType = 9;

    // The smithmagic skill of amulets and rings, as client 3.7.14.18 has it (D623).
    public const int JewelmagusSkillId = 168;

    // Another ring, of the same lines, which a ring's setup is copied to.
    public const int RingTwinId = 9_001;

    // The other ring's set, and its name's text, which the app's texts give (D643).
    public const int RingSetId = 1;
    public const int RingSetNameId = 1_201;

    // An effect's description is the text of this plus its id: « #1{{~1~2 à }}#2 Vitalité », which the app's texts give (D643).
    public const int EffectDescriptions = 2_000;

    public static readonly (int Effect, int Characteristic, float PowerRate, int Least, int Most, int Rune, int Bonus)[] RingLines =
    [
        (118, 10, 1, 26, 40, 1_519, 1),
        (174, 44, 0.1f, 101, 200, 7_448, 10),
        (176, 48, 3, 6, 15, 7_451, 1),
        (119, 14, 1, 21, 30, 1_524, 1),
        (VitalityEffect, 11, 0.2f, 71, 100, VitalityRuneId, 5),
        (112, 16, 20, 4, 5, 7_435, 1),
        (117, 19, 51, 1, 0, 7_438, 1),
        (124, 12, 3, 11, 20, 1_521, 1),
        (115, 18, 10, 3, 5, 7_433, 1),
        (126, 15, 1, 26, 40, 1_522, 1),
    ];

    // The Pa runes DofusFM picks to raise those of the ring's lines it does not raise by a normal one; vitality's is PaVitalityRuneId.
    public static readonly (int Effect, int Rune, int Bonus)[] RingPaRunes =
    [
        (118, 1_545, 3),
        (174, 7_449, 30),
        (176, 10_057, 3),
        (119, 1_551, 3),
        (124, 1_546, 3),
        (126, 1_547, 3),
    ];

    // Items', professions' and monsters' icons are 64 pixels square in a pack (D136).
    private const int IconSize = 64;

    private static readonly string[] _weaponZones = ["P"];
    // The characteristics' pictures, a hue each: those of the amulet's and the ring's lines.
    private static readonly SortedDictionary<int, (byte Red, byte Green, byte Blue)> _characteristicHues = new()
    {
        [1] = (0x4F, 0xA8, 0xF0),
        [10] = (0xB5, 0x6B, 0x3C),
        [11] = (0xE5, 0x4B, 0x4B),
        [12] = (0xB0, 0x7C, 0xE8),
        [13] = (0x3F, 0x9F, 0xE0),
        [14] = (0x4C, 0xB8, 0x5C),
        [15] = (0xE8, 0x6A, 0x2E),
        [16] = (0xC0, 0xC0, 0xC0),
        [18] = (0xF0, 0xC0, 0x40),
        [19] = (0x60, 0xC8, 0xC8),
        [23] = (0x5C, 0xC0, 0x70),
        [44] = (0xF0, 0xA0, 0x30),
        [48] = (0xD8, 0xD0, 0x60),
    };

    private static readonly string[] _keywords = ["actionPoints", "strength", "vitality", "wisdom", "chance", "agility", "intelligence", "allDamagesBonus", "criticalHit", "range", "movementPoints", "initiative", "magicFind"];

    private static readonly RelaySettings _settings = new()
    {
        Address = RelaySettings.DefaultAddress,
        Ports = RelaySettings.DefaultPorts,
        GamePorts = RelaySettings.DefaultGamePorts,
        ClientDirectory = "no-client",
        RedirectDirectory = "no-redirect",
    };

    private readonly TemporaryDirectory _directory = new();
    private readonly GamePack _pack;
    private readonly ILoggerFactory _logs;
    private readonly GameAccounts _accounts;
    private readonly RelayDecoder _decoder;
    private readonly List<TestConnection> _connections = [];

    public static GameAccount Account { get; } = new(AccountId, "nickname", "tag");

    public static CharacterKey Key { get; } = new(AccountId, CharacterId);

    public static GameAccount SubscribedAccount { get; } = Account with { SubscriptionEnd = DateTimeOffset.MaxValue };

    public FakeTimeProvider Time { get; } = new();

    public FakeLogCollector Log { get; } = new();

    public ProtocolTranslation Translation { get; } = TestGame.Translation();

    public GameMaps Maps { get; }

    public GameWorld World { get; }

    public GameTables Tables { get; }

    public GraphicPlaces Places { get; }

    public Bots Bots { get; }

    public TestPlay(params int[] blocked)
        : this([], blocked)
    {
    }

    /// <summary>A play whose game connections other observers see too, after the bots.</summary>
    public TestPlay(IReadOnlyList<IGameObserver> observers, params int[] blocked)
        : this(observers, [], blocked)
    {
    }

    private TestPlay(IReadOnlyList<IGameObserver> observers, IReadOnlyList<NpcWay> npcWays, int[] blocked, int[]? otherZone = null, bool otherZoneIsEntered = true, int[]? ledge = null, bool shutMap = false, bool insideLeft = false, bool longDungeon = false)
    {
        var path = _directory.Combine("data-3.pack");

        File.WriteAllBytes(path, Pack(blocked, otherZone ?? [], otherZoneIsEntered, ledge ?? [], shutMap, insideLeft, longDungeon));
        _pack = GamePack.Open(path);
        Maps = new GameMaps(_pack);
        World = new GameWorld(_pack);
        Tables = new GameTables(_pack);
        Places = new GraphicPlaces(_pack, World);
        _logs = LoggerFactory.Create(logging => logging.AddProvider(new FakeLoggerProvider(Log)).SetMinimumLevel(LogLevel.Debug));
        // The wait between two steps is a test's own to ask for: the others drive their steps by the server's answers alone.
        Bots = new Bots(Maps, World, Tables, Time, _logs, npcWays) { Delays = BotDelays.Measured with { BetweenSteps = TimeSpan.Zero } };
        _accounts = new GameAccounts(_settings.SelectionLifetime, Time);
        _decoder = new RelayDecoder(Translation, new GameServerSelections(_settings, Time), _accounts, [Bots, .. observers], _logs);
    }

    /// <summary>A play whose journeys go through an NPC's way: the NPC who is no banker, in <see cref="InsideMapId"/>, leads to <see cref="NorthMapId"/> by <see cref="WayReplyId"/> then <see cref="WayLastReplyId"/> (D253).</summary>
    public static TestPlay ThroughAnNpc()
    {
        return new TestPlay([], [new NpcWay(InsideMapId, WayNpcId, new[] { WayReplyId, WayLastReplyId }.ToFrozenSet(), NorthMapId)], []);
    }

    /// <summary>A play whose first map has cells in a second roleplay zone, the character's own being the first (D424); the second leaves east from the first of its cells, and is entered from east by a map action from <see cref="EastOtherZoneActionCell"/> (D425).</summary>
    /// <param name="otherZone">The cells of the second zone: walkable, but not the zone the character walks in.</param>
    public static TestPlay WithASecondZone(params int[] otherZone)
    {
        return new TestPlay([], [], [], otherZone);
    }

    /// <summary>A play whose first map holds stairs and a ledge, as a mine's (D495): the ledge's cells lie on <see cref="LedgeFloor"/>, the others on floor 0, cell <see cref="StairCell"/> a stair, so that floors count and no step joins the ledge to the rest (D86).</summary>
    /// <param name="ledge">The ledge's cells, in the character's zone.</param>
    public static TestPlay WithALedge(params int[] ledge)
    {
        return new TestPlay([], [], [], null, true, ledge);
    }

    /// <summary>A play like <see cref="WithASecondZone"/> whose second zone no way leads into: the graph holds its vertex, and nothing enters it.</summary>
    /// <param name="otherZone">The cells of the second zone.</param>
    public static TestPlay WithASecondZoneNoWayLeadsTo(params int[] otherZone)
    {
        return new TestPlay([], [], [], otherZone, false);
    }

    /// <summary>A play whose sub-area holds one more map, <see cref="ShutMapId"/>, an ash tree on it, that no way leads to: the graph holds its vertex, and nothing enters it, as the maps behind a door's criterion the owner's farmer sought (D571).</summary>
    public static TestPlay WithAMapNoWayLeadsTo()
    {
        return new TestPlay([], [], [], null, true, null, true);
    }

    /// <summary>A play whose <see cref="InsideMapId"/> is left by a map action from <see cref="OtherActionCell"/> to <see cref="MapId"/>, as a marketplace's inside is (D626).</summary>
    /// <param name="observers">The observers that see the game connections too, after the bots.</param>
    public static TestPlay WithAnInsideLeft(IReadOnlyList<IGameObserver> observers)
    {
        return new TestPlay(observers, [], [], null, true, null, false, true);
    }

    /// <summary>A play whose <see cref="DungeonId"/> has three rooms, <see cref="OtherInsideMapId"/>, <see cref="NorthMapId"/> and <see cref="EastMapId"/>, the other dungeons none (D650).</summary>
    public static TestPlay WithALongDungeon()
    {
        return new TestPlay([], [], [], null, true, null, false, false, true);
    }

    /// <summary>The character as the server's confirmation of the choice describes it.</summary>
    public static CharacterSelectionEvent Chosen(long characterId = CharacterId, string name = "Character", int level = 200)
    {
        return new CharacterSelectionEvent
        {
            Success = new CharacterSelectionEvent.Types.Success
            {
                Character = new Character { Id = characterId, Basics = new CharacterBasics { Name = name, Level = level } },
            },
        };
    }

    /// <summary>What is on the map, the character on a cell; on <see cref="MapId"/>, the tree and the door; in <see cref="InsideMapId"/>, the banker and another NPC.</summary>
    public static MapInformationEvent Information(int cell, long mapId = MapId, long characterId = CharacterId)
    {
        var information = new MapInformationEvent
        {
            MapId = mapId,
            SubAreaId = SubAreaId,
            Actors =
            {
                new Actor { Id = -1, Disposition = new ActorDisposition { CellId = 101 } },
                new Actor { Id = characterId, Disposition = new ActorDisposition { CellId = cell } },
            },
        };

        if (mapId is InsideMapId)
        {
            information.Actors.Add(Npc(WayActorId, WayNpcId, 302));
            information.Actors.Add(Npc(BankerActorId, BankerNpcId, 259));
        }

        if (mapId is MapId)
        {
            information.InteractiveElements.Add(Tree(enabled: true));
            information.InteractiveElements.Add(new InteractiveElement
            {
                ElementId = DoorElementId,
                InteractiveId = 316,
                OnCurrentMap = true,
                EnabledSkills = { new InteractiveSkill { SkillId = WorldPathfinder.DoorSkillId, InstanceId = DoorInstanceId } },
            });
            information.StatedElements.Add(new StatedElement { ElementId = TreeElementId, CellId = TreeCell, State = 0, OnCurrentMap = true });

            // A tree of the map north, as the information lists the neighbouring maps' elements.
            information.InteractiveElements.Add(new InteractiveElement
            {
                ElementId = NeighboursElementId,
                InteractiveId = 34,
                EnabledSkills = { new InteractiveSkill { SkillId = TreeSkillId, InstanceId = 4_478 } },
            });
            information.StatedElements.Add(new StatedElement { ElementId = NeighboursElementId, CellId = NeighboursElementCell, State = 0 });
        }

        return information;
    }

    /// <summary>The tree, its skill offered or not, as the server describes it.</summary>
    public static InteractiveElement Tree(bool enabled)
    {
        var skill = new InteractiveSkill { SkillId = TreeSkillId, InstanceId = TreeInstanceId };
        var tree = new InteractiveElement { ElementId = TreeElementId, InteractiveId = 34, OnCurrentMap = true };

        (enabled ? tree.EnabledSkills : tree.DisabledSkills).Add(skill);

        return tree;
    }

    private static Actor Npc(long actorId, int npcId, int cell)
    {
        return new Actor
        {
            Id = actorId,
            Disposition = new ActorDisposition { CellId = cell },
            Information = new ActorInformation { Roleplay = new RoleplayActor { Npc = new NpcActor { NpcId = npcId } } },
        };
    }

    /// <summary>An icon of the test's own, nothing of the client's: a disc of one colour on a transparent square.</summary>
    private static byte[] Disc(byte red, byte green, byte blue)
    {
        var pixels = new byte[IconSize * IconSize * 4];
        var center = (IconSize - 1) / 2.0;

        for (var y = 0; y < IconSize; y++)
        {
            for (var x = 0; x < IconSize; x++)
            {
                if (Math.Pow(x - center, 2) + Math.Pow(y - center, 2) > Math.Pow(IconSize * 0.42, 2))
                    continue;

                var at = ((y * IconSize) + x) * 4;

                (pixels[at], pixels[at + 1], pixels[at + 2], pixels[at + 3]) = (red, green, blue, 255);
            }
        }

        return pixels;
    }

    // Smithmagic's items and runes drawn as discs: the items gold, each family's runes lighter by their tier, so that a test's drawing tells them apart.
    private static int SmithmagicIconOf(int itemId)
    {
        return 90_000 + itemId;
    }

    private static IEnumerable<(int Id, byte[] Pixels)> SmithmagicIcons()
    {
        int[] normal = [VitalityRuneId, ChanceRuneId, MovementRuneId, ActionRuneId, .. RingLines.Select(line => line.Rune)];
        int[] pa = [PaVitalityRuneId, PaChanceRuneId, .. RingPaRunes.Select(rune => rune.Rune)];
        var icons = new Dictionary<int, byte[]>
        {
            [SmithmagicIconOf(AmuletId)] = Disc(0xE3, 0xB3, 0x41),
            [SmithmagicIconOf(RingId)] = Disc(0xC9, 0xCF, 0xD6),
            [SmithmagicIconOf(RaVitalityRuneId)] = Disc(0xF2, 0x8C, 0x38),
            [SmithmagicIconOf(RaChanceRuneId)] = Disc(0xF2, 0x8C, 0x38),
        };

        foreach (var rune in normal)
            icons.TryAdd(SmithmagicIconOf(rune), Disc(0x5B, 0x9B, 0xE6));

        foreach (var rune in pa)
            icons.TryAdd(SmithmagicIconOf(rune), Disc(0xA7, 0x7B, 0xF0));

        return icons.OrderBy(icon => icon.Key).Select(icon => (icon.Key, icon.Value));
    }

    private static ChallengeCatalog Challenges()
    {
        // Zombie, Versatile and Prudent, as client 3.7.14.18 numbers them, and Premier, played for since D497.
        string[] completions = ["TM=1,0", "CK~1", "SAt0", "TD>1,hc0,e1"];
        string[] activations = ["GL>4,0", "GL>4,0", "GL>4,0", "GL>4,0"];

        return new ChallengeCatalog(
            new Challenge[] { new(ZombieChallenge, 742, 1_194_110, 1, 1, 0, 0, 0), new(3, 851_058, 1_019_192, 1, 3, 0, 0, 0), new(VersatileChallenge, 4_007, 1_008_210, 1, 6, 0, 0, 0), new(PrudentChallenge, 4_041, 1_008_244, 1, 40, 0, 0, 0) },
            ReadOnlyMemory<int>.Empty,
            completions,
            activations);
    }

    // A long dungeon makes DungeonId's rooms three, EastMapId its third, and leaves the other dungeons none (D650).
    private static DungeonCatalog Dungeons(bool longDungeon)
    {
        var rooms = longDungeon ? 3 : 2;
        var otherRooms = longDungeon ? 0 : 1;

        return new DungeonCatalog(
            new Dungeon[]
            {
                new(DungeonId, 52_011, 20, 30, InsideMapId, InsideMapId, true, 0, rooms, 0, 1, 0, 1, 0, 0),
                new(HighDungeonId, 52_012, 201, 201, InsideMapId, InsideMapId, false, rooms, 0, 1, 1, 1, 0, 0, 0),
                new(OtherDungeonId, 52_013, 1, 1, InsideMapId, InsideMapId, false, rooms, otherRooms, 2, 1, 1, 0, 0, 1),
                new(FarDungeonId, 52_014, 1, 1, AwayZaapMapId, AwayZaapMapId, false, 3, 0, 3, 0, 1, 0, 1, 0),
            },
            new[] { OtherInsideMapId, NorthMapId, EastMapId },
            new DungeonObject[] { new(DungeonKeyId, 1), new(DungeonKeyId, 1), new(DungeonKeyId, 1) },
            new[] { MuldoId },
            new[] { SubAreaId },
            new[] { KeyReplyId },
            new[] { KeyringReplyId },
            new[] { ConfirmReplyId },
            new[] { DungeonExitReplyId });
    }

    private static byte[] Pack(int[] blocked, int[] otherZone, bool otherZoneIsEntered, int[] ledge, bool shutMap, bool insideLeft, bool longDungeon)
    {
        var cells = Enumerable.Range(0, MapData.CellCount).Select(cell => blocked.Contains(cell) ? Wall() : Walkable(cell, otherZone.Contains(cell) ? 2 : 1, ledge.Contains(cell) ? LedgeFloor : 0, ledge.Length > 0 && cell == StairCell ? 1 : 0)).ToArray();
        var open = Enumerable.Range(0, MapData.CellCount).Select(cell => Walkable(cell)).ToArray();
        var info = new PackInfo { ClientVersion = TestInstall.Version, Fingerprint = "0123456789abcdef", ExtractorVersion = "0.0.0-test" };

        using var stream = new MemoryStream();

        using (var writer = new PackWriter(stream, info, 3))
        {
            writer.Add(MapData.EntryName(MapId), new MapData(MapId, NorthMapId, 0, 0, 0, cells, new[] { new MapInteractive(TreeElementId, TreeCell, TreeGfxId), new MapInteractive(DoorElementId, DoorCell, DoorGfxId) }));
            writer.Add(MapData.EntryName(NorthMapId), new MapData(NorthMapId, 0, MapId, 0, 0, open, new[] { new MapInteractive(NeighboursElementId, NeighboursElementCell, TreeGfxId) }));
            writer.Add(MapData.EntryName(EastMapId), new MapData(EastMapId, 0, 0, MapId, 0, open, new[] { new MapInteractive(BushElementId, 300, BushGfxId), new MapInteractive(StallElementId, StallCell, BushGfxId) }));
            writer.Add(MapData.EntryName(InsideMapId), new MapData(InsideMapId, 0, 0, 0, 0, open, new[] { new MapInteractive(ChestElementId, 300, ChestGfxId) }));
            writer.Add(MapData.EntryName(OtherInsideMapId), new MapData(OtherInsideMapId, 0, 0, 0, 0, open, Array.Empty<MapInteractive>()));

            if (shutMap)
                writer.Add(MapData.EntryName(ShutMapId), new MapData(ShutMapId, 0, 0, 0, 0, open, new[] { new MapInteractive(NeighboursElementId + 1, TreeCell, TreeGfxId) }));

            writer.Add(WorldGraph.EntryName, Graph(otherZone, otherZoneIsEntered, shutMap, insideLeft));
            writer.Add(WorldAtlas.EntryName, Atlas(shutMap));
            writer.Add(BankCatalog.EntryName, new BankCatalog(new[] { new Bank(2_756, MapId) }, new[] { new Banker(BankerNpcId, 0, 0, 2) }, new[] { 64_360, ChestReplyId }));
            writer.Add(ItemCatalog.EntryName, new ItemCatalog(((Item[])[new Item(Ash, 403, 38, 1, 5, AshIconId), new Item(Bread, 468, 33, 1, 1, 0, 12, 12), new Item(Chestnut, 404, 38, 20, 5, ChestnutIconId), new Item(Loaf, 1_737, 33, 110, 1, 0, 30, 40), new Item(Amulet, 2_478, AmuletType, 1, 10, 0), new Item(WheatBag, 7_941, 100, 1, 1, 0), new Item(Weightless, 11_267, 12, 1, 0, 0), new Item(QuestObject, 13_352, QuestType, 1, 0, 0), new Item(ClassPotion, 16_147, 12, 1, 1, 0), new Item(CosmeticShield, 31_100, CosmeticType, 1, 1, 0), new Item(ActionRuneId, 1_557, RuneType, 1, 1, SmithmagicIconOf(ActionRuneId)), new Item(MovementRuneId, 1_558, RuneType, 1, 1, SmithmagicIconOf(MovementRuneId)), new Item(VitalityRuneId, 1_523, RuneType, 1, 1, SmithmagicIconOf(VitalityRuneId)), new Item(ChanceRuneId, 1_525, RuneType, 1, 1, SmithmagicIconOf(ChanceRuneId)), new Item(PaVitalityRuneId, 1_548, RuneType, 1, 1, SmithmagicIconOf(PaVitalityRuneId)), new Item(PaChanceRuneId, 1_550, RuneType, 1, 1, SmithmagicIconOf(PaChanceRuneId)), new Item(RaVitalityRuneId, 1_554, RuneType, 1, 1, SmithmagicIconOf(RaVitalityRuneId)), new Item(RaChanceRuneId, 1_556, RuneType, 1, 1, SmithmagicIconOf(RaChanceRuneId)), new Item(AmuletId, 8_253, AmuletType, 20, 3, SmithmagicIconOf(AmuletId)), new Item(RingId, 9_000, RingType, 120, 3, SmithmagicIconOf(RingId)), new Item(RingTwinId, 9_001, RingType, 110, 3, SmithmagicIconOf(RingId)), .. RingLines.Where(line => line.Rune != VitalityRuneId).Select(line => new Item(line.Rune, line.Rune, RuneType, 1, 1, SmithmagicIconOf(line.Rune))), .. RingPaRunes.Select(rune => new Item(rune.Rune, rune.Rune, RuneType, 1, 1, SmithmagicIconOf(rune.Rune)))]).OrderBy(item => item.Id).ToArray(), new[] { new ItemType(AmuletType, 1_001, 1, (int)ItemCategory.Equipment), new ItemType(RingType, 1_009, 3, 0), new ItemType(12, 1_012, 6, 1), new ItemType(33, 1_033, 6, 1), new ItemType(WoodType, 1_038, 9, 2), new ItemType(RuneType, 1_078, 9, 2), new ItemType(100, 1_100, 6, 1), new ItemType(QuestType, 1_148, 14, (int)ItemCategory.Quest), new ItemType(CosmeticType, 1_248, 22, 0) }));
            writer.Add(ItemEffectCatalog.EntryName, ItemEffects());
            writer.Add(CharacteristicCatalog.EntryName, new CharacteristicCatalog(
                new Characteristic[] { new(1, 704, 1, 1, Characteristic.NoFormula, true, false), new(10, 705, 1, 5, Characteristic.NoFormula, true, true), new(11, 701, 1, 2, Characteristic.NoFormula, true, true), new(12, 706, 1, 6, Characteristic.NoFormula, true, true), new(13, 702, 1, 3, Characteristic.NoFormula, true, true), new(14, 707, 1, 7, Characteristic.NoFormula, true, true), new(15, 708, 1, 8, Characteristic.NoFormula, true, true), new(16, 709, 1, 9, Characteristic.NoFormula, true, false), new(18, 710, 1, 10, Characteristic.NoFormula, true, false), new(19, 711, 1, 11, Characteristic.NoFormula, true, false), new(23, 703, 1, 4, Characteristic.NoFormula, true, false), new(44, 712, 1, 12, Characteristic.NoFormula, true, false), new(48, 713, 1, 13, Characteristic.NoFormula, true, false) },
                _keywords,
                ReadOnlyMemory<int>.Empty,
                ReadOnlyMemory<string>.Empty));
            writer.Add(IconCatalog.EntryName, new IconCatalog(
                new IconTable(IconSize, (int[])[AshIconId, ChestnutIconId, .. SmithmagicIcons().Select(icon => icon.Id)], (byte[])[.. Disc(0x8B, 0xC3, 0x4A), .. Disc(0x9C, 0x5B, 0x2E), .. SmithmagicIcons().SelectMany(icon => icon.Pixels)]),
                new IconTable(IconSize, new[] { LumberjackIconId }, Disc(0x3B, 0x82, 0xF6)),
                new IconTable(48, Array.Empty<int>(), Array.Empty<byte>()),
                new IconTable(IconSize, Array.Empty<int>(), Array.Empty<byte>()),
                new IconTable(IconSize, new[] { IconCatalog.HeadOf(5, true), IconCatalog.HeadOf(8, false) }, Disc(0x5B, 0x8D, 0xD6).Concat(Disc(0xC8, 0x6A, 0x3E)).ToArray()),
                new IconTable(IconSize, Enum.GetValues<GameGlyph>().Where(glyph => glyph is not GameGlyph.None).Select(glyph => (int)glyph).ToArray(), Enum.GetValues<GameGlyph>().Where(glyph => glyph is not GameGlyph.None).SelectMany(_ => Disc(0xFF, 0xFF, 0xFF)).ToArray())));
            writer.Add(IconCatalog.CharacteristicsEntryName, new IconTable(IconSize, (int[])[.. _characteristicHues.Keys], (byte[])[.. _characteristicHues.Values.SelectMany(hue => Disc(hue.Red, hue.Green, hue.Blue))]));
            writer.Add(SpellCatalog.EntryName, Spells());
            writer.Add(ChallengeCatalog.EntryName, Challenges());
            writer.Add(DungeonCatalog.EntryName, Dungeons(longDungeon));
            // The kinds the server names the tests' elements by: the tree, a smithmagic workshop, the door and the runes' marketplace.
            writer.Add(InteractiveCatalog.EntryName, new InteractiveCatalog(new Interactive[] { new(34, 90_034), new(120, 90_120), new(316, 90_316), new(318, 90_318) }));
            writer.Add(HintCatalog.EntryName, new HintCatalog(new[] { new Hint(2_926, 2, 220, 3_414, EastMapId, 1, 1, 0, 0), new Hint(2_927, 3, 308, 3_415, EastMapId, 1, 1, 0, 0), new Hint(2_928, 2, 226, 3_416, EastMapId, 1, 1, 0, 0), new Hint(2_929, 2, 228, 3_417, MapId, 1, 1, 0, 0), new Hint(2_930, 2, 227, 3_418, NorthMapId, 1, 1, 0, 0), new Hint(2_931, 2, 229, 3_419, NorthMapId, 1, 1, 0, 0) }, new[] { new HintCategory(2, 1), new HintCategory(3, 2) }, new IconTable(IconSize, Array.Empty<int>(), Array.Empty<byte>())));
            writer.Add(WeaponCatalog.EntryName, new WeaponCatalog(
                new[] { new Weapon { ItemId = SwordItemId, TypeId = 6, ApCost = 3, MinRange = 1, Range = 1, CriticalHitProbability = 0, MaxCastPerTurn = 1, Properties = SpellLevelProperties.CastTestLos, FirstEffect = 0, EffectCount = 1 } },
                new[] { new WeaponEffect { EffectId = 97, DiceNum = 20, DiceSide = 25 } },
                new[] { new WeaponType { Id = 6, Zone = 0 } },
                _weaponZones));
            writer.Add(SpellStateCatalog.EntryName, new SpellStateCatalog(Array.Empty<SpellState>(), ReadOnlyMemory<int>.Empty));
            writer.Add(EffectCatalog.EntryName, new EffectCatalog(((Effect[])
            [
                new(97, 0, 0, '\0', 2, 1, 0, 0, 0, 0, EffectProperties.UseInFight),
                new(108, 0, 0, '\0', 2, 2, 0, 0, 0, 0, EffectProperties.UseInFight),
                new(ActionEffect, EffectDescriptions + ActionEffect, 1, '+', 0, -1, 1, 0, 100, 0, EffectProperties.None),
                new(ChanceEffect, EffectDescriptions + ChanceEffect, 13, '+', 0, -1, 1, 0, 1, 0, EffectProperties.None),
                new(VitalityEffect, EffectDescriptions + VitalityEffect, 11, '+', 0, -1, 1, 0, 0.2f, 0, EffectProperties.None),
                new(MovementEffect, EffectDescriptions + MovementEffect, 23, '+', 0, -1, 1, 0, 90, 0, EffectProperties.None),
                .. RingLines.Where(line => line.Effect != VitalityEffect).Select(line => new Effect(line.Effect, EffectDescriptions + line.Effect, line.Characteristic, '+', 0, -1, 1, 0, line.PowerRate, 0, EffectProperties.None)),
            ]).OrderBy(effect => effect.Id).ToArray()));
            writer.Add(ItemSetCatalog.EntryName, new ItemSetCatalog(new[] { new ItemSet(RingSetId, RingSetNameId) }, new[] { new ItemSetMember(RingTwinId, RingSetId) }));
            writer.Add(MonsterCatalog.EntryName, new MonsterCatalog(
                new[] { new Monster { Id = LarvaId, FirstGrade = 0, GradeCount = 2 }, new Monster { Id = MuldoId, Race = MuldoRace, FirstGrade = 2, GradeCount = 1 }, new Monster { Id = ArchmonsterId, Properties = MonsterProperties.IsMiniBoss, FirstGrade = 3, GradeCount = 1 } },
                new[] { new MonsterGrade { Grade = 1, Level = 10 }, new MonsterGrade { Grade = 2, Level = 14 }, new MonsterGrade { Grade = 1, Level = 62 }, new MonsterGrade { Grade = 1, Level = 12 } },
                Array.Empty<MonsterSpell>(),
                Array.Empty<byte>(),
                Array.Empty<MonsterRatio>(),
                Array.Empty<MonsterRace>(),
                Array.Empty<MonsterRace>()));
            writer.Add(BreedCatalog.EntryName, new BreedCatalog(Array.Empty<Breed>(), Array.Empty<int>(), Array.Empty<BreedRole>(), Array.Empty<BreedRoleValue>(), Array.Empty<BreedStatCost>(), Array.Empty<BreedLineage>(), Array.Empty<BreedLineageSpell>()));
            writer.Add(JobCatalog.EntryName, new JobCatalog(
                new[] { new Job(Job.Base, 0, Job.NoIcon), new Job(Lumberjack, 202, LumberjackIconId) },
                new[] { new Skill(ChestnutSkillId, 0, Lumberjack, Chestnut, 20, 1, false), new Skill(TreeSkillId, 0, Lumberjack, Ash, 1, 1, false), new Skill(WorldPathfinder.DoorSkillId, 0, Job.Base, Skill.NoItem, 0, 1, false) }));
            writer.Add(ForgemagusCatalog.EntryName, new ForgemagusCatalog(new[] { new ForgemagusType(AmuletType, JewelmagusSkillId), new ForgemagusType(RingType, JewelmagusSkillId) }));
            writer.Complete();
        }

        return stream.ToArray();
    }

    // The amulet's lines and the runes' bonuses, as client 3.7.14.18 gives them: Rune Vi 5, Pa Vi 15, Ra Vi 50, Rune Cha 1,
    // Pa Cha 3, Ra Cha 10, Rune Ga Pme and Rune Ga Pa 1 (D617).
    private static ItemEffectCatalog ItemEffects()
    {
        (int Item, (int Effect, int Least, int Most)[] Effects)[] items =
        [
            (ActionRuneId, [(ActionEffect, 1, 0)]),
            (VitalityRuneId, [(VitalityEffect, 5, 0)]),
            (ChanceRuneId, [(ChanceEffect, 1, 0)]),
            (PaVitalityRuneId, [(VitalityEffect, 15, 0)]),
            (PaChanceRuneId, [(ChanceEffect, 3, 0)]),
            (RaVitalityRuneId, [(VitalityEffect, 50, 0)]),
            (RaChanceRuneId, [(ChanceEffect, 10, 0)]),
            (MovementRuneId, [(MovementEffect, 1, 0)]),
            (NowelBoostId, [(ItemEffectCatalog.AlterationEffectId, NowelAlteration, 0)]),
            (AmuletId, [(VitalityEffect, 16, 20), (ChanceEffect, 16, 20), (MovementEffect, 0, 1)]),
            (RingId, [.. RingLines.Select(line => (line.Effect, line.Least, line.Most))]),
            (RingTwinId, [.. RingLines.Select(line => (line.Effect, line.Least, line.Most))]),
            .. RingLines.Where(line => line.Rune != VitalityRuneId).Select(line => (line.Rune, new[] { (line.Effect, line.Bonus, 0) })),
            .. RingPaRunes.Select(rune => (rune.Rune, new[] { (rune.Effect, rune.Bonus, 0) })),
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

    private static SpellCatalog Spells()
    {
        var point = new SpellZone { Shape = SpellZoneShape.Point, Size = 1, DamageDecreaseStepPercent = 10, MaxDamageDecreaseApplyCount = 4, ForcedDirection = -1 };
        SpellLevel[] levels =
        [
            new SpellLevel { Id = BlowLevelId, SpellId = BlowSpellId, Grade = 1, ApCost = 3, MinRange = 1, Range = 4, StatesCriterion = SpellLevel.NoCriterion, FirstEffect = 0, EffectCount = 1 },
            new SpellLevel { Id = SoulLevelId, SpellId = D3B.Bot.Fights.SoulCapture.SpellId, Grade = 1, ApCost = 4, MinRange = 0, Range = 0, MinCastInterval = 3, StatesCriterion = 4, FirstEffect = 1, EffectCount = 0 },
            new SpellLevel { Id = 10_461, SpellId = 0, Grade = 1, ApCost = 3, MinRange = 1, Range = 1, StatesCriterion = SpellLevel.NoCriterion, FirstEffect = 1, EffectCount = 1 },
            new SpellLevel { Id = TamingLevelId, SpellId = TamingSpellId, Grade = 1, ApCost = 1, MinRange = 1, Range = 7, MinCastInterval = 63, StatesCriterion = SpellLevel.NoCriterion, FirstEffect = 2, EffectCount = 0 },
        ];
        SpellEffect[] effects =
        [
            new SpellEffect { Uid = 1, EffectId = 97, TargetMask = 0, Triggers = 1, DiceNum = 10, DiceSide = 12, Zone = point },
            new SpellEffect { Uid = 2, EffectId = 97, TargetMask = 3, Triggers = 1, DiceNum = 6, DiceSide = 7, Zone = point },
        ];
        Spell[] spells = [new Spell { Id = 0, NameId = 1, FirstLevel = 0, LevelCount = 1 }, new Spell { Id = BlowSpellId, NameId = BlowSpellId, FirstLevel = 1, LevelCount = 1 }, new Spell { Id = D3B.Bot.Fights.SoulCapture.SpellId, NameId = 3, FirstLevel = 2, LevelCount = 1 }, new Spell { Id = TamingSpellId, NameId = 2, FirstLevel = 3, LevelCount = 1 }];
        int[] levelIds = [10_461, BlowLevelId, SoulLevelId, TamingLevelId];
        string[] strings = ["A", "I", "a", "a,A", $"HS={SoulStoneState}"];

        return new SpellCatalog(spells, levels, levelIds, effects, Array.Empty<SpellPreviewZone>(), Array.Empty<int>(), strings, Array.Empty<SpellVariant>(), Array.Empty<SpellBomb>(), Array.Empty<SpellBombWall>());
    }

    private static MapCell Walkable(int cell, int zone = 1, int floor = 0, int moveZone = 0)
    {
        var leaves = Enumerable.Range(0, MapCell.DirectionCount / 2).Select(side => 2 * side).Where(direction => MapGeometry.Neighbour(cell, direction) < 0);

        return new MapCell(MapCellProperties.Walkable | MapCellProperties.LineOfSight, floor, 0, leaves.Sum(direction => 1 << direction), moveZone, zone << 4, 0);
    }

    private static MapCell Wall()
    {
        return new MapCell(MapCellProperties.None, 0, 0, 0, 0, 0, 0);
    }

    private static WorldGraph Graph(int[] otherZone, bool otherZoneIsEntered, bool shutMap, bool insideLeft)
    {
        // Vertices in ascending order of map and zone: north, the first and its second zone if it has one, east, inside, the other inside.
        List<(long Map, int Zone)> vertices = [(NorthMapId, 1), (MapId, 1), (EastMapId, 1), (InsideMapId, 1), (OtherInsideMapId, 1)];
        List<((long Map, int Zone) From, (long Map, int Zone) To, WorldTransition Transition)> moves =
        [
            ((NorthMapId, 1), (MapId, 1), Transition(WorldTransitionType.Scroll, 2, 539, MapId)),
            ((MapId, 1), (NorthMapId, 1), Transition(WorldTransitionType.Scroll, 6, 6, NorthMapId)),
            ((MapId, 1), (NorthMapId, 1), Transition(WorldTransitionType.MapAction, WorldTransition.NoDirection, NorthActionCell, NorthMapId)),
            ((MapId, 1), (EastMapId, 1), Transition(WorldTransitionType.MapAction, WorldTransition.NoDirection, ActionCell, EastMapId)),
            ((MapId, 1), (InsideMapId, 1), new(WorldTransitionType.Interactive, WorldTransition.NoDirection, DoorCell, WorldPathfinder.DoorSkillId, InsideMapId, DoorElementId, WorldTransition.None)),
            ((MapId, 1), (OtherInsideMapId, 1), new(WorldTransitionType.Interactive, WorldTransition.NoDirection, DoorCell, WorldPathfinder.DoorSkillId, OtherInsideMapId, DoorElementId, WorldTransition.None)),
            ((EastMapId, 1), (MapId, 1), Transition(WorldTransitionType.Scroll, 4, 252, MapId)),
            ((OtherInsideMapId, 1), (MapId, 1), Transition(WorldTransitionType.MapAction, WorldTransition.NoDirection, OtherActionCell, MapId)),
        ];

        if (insideLeft)
            moves.Add(((InsideMapId, 1), (MapId, 1), Transition(WorldTransitionType.MapAction, WorldTransition.NoDirection, OtherActionCell, MapId)));

        // The graph holds no edge between two zones of a map: the second zone leaves east by a map action from its first cell, and is entered from east by another (D425).
        if (otherZone.Length > 0)
        {
            vertices.Add((MapId, 2));
            moves.Add(((MapId, 2), (EastMapId, 1), Transition(WorldTransitionType.MapAction, WorldTransition.NoDirection, otherZone[0], EastMapId)));

            if (otherZoneIsEntered)
                moves.Add(((EastMapId, 1), (MapId, 2), Transition(WorldTransitionType.MapAction, WorldTransition.NoDirection, EastOtherZoneActionCell, MapId)));
        }

        // Left by a scroll to the first map, entered by none.
        if (shutMap)
        {
            vertices.Add((ShutMapId, 1));
            moves.Add(((ShutMapId, 1), (MapId, 1), Transition(WorldTransitionType.Scroll, 2, 539, MapId)));
        }

        vertices.Sort();

        var edges = new List<WorldEdge>();
        var transitions = new List<WorldTransition>();

        foreach (var group in moves.GroupBy(move => (From: vertices.IndexOf(move.From), To: vertices.IndexOf(move.To))).OrderBy(group => group.Key))
        {
            edges.Add(new WorldEdge(group.Key.From, group.Key.To, transitions.Count, group.Count()));
            transitions.AddRange(group.Select(move => move.Transition));
        }

        return new WorldGraph(vertices.Select(vertex => new WorldVertex(vertex.Map, vertex.Zone)).ToArray(), edges.ToArray(), transitions.ToArray(), Array.Empty<string>());
    }

    private static WorldTransition Transition(WorldTransitionType type, int direction, int cell, long mapId)
    {
        return new WorldTransition(type, direction, cell, WorldTransition.None, mapId, WorldTransition.None, WorldTransition.None);
    }

    private static WorldAtlas Atlas(bool shutMap)
    {
        MapPosition[] positions =
        [
            .. shutMap ? [new MapPosition(ShutMapId, 4, -20, SubAreaId, 1, 0, 0)] : Array.Empty<MapPosition>(),
            new(NorthMapId, 4, -19, SubAreaId, 1, 0, TeleportFlag),
            new(MapId, 4, -18, SubAreaId, 1, 0, TeleportFlag),
            new(EastMapId, 5, -18, SubAreaId, 1, 0, TeleportFlag),
            new(InsideMapId, 4, -18, SubAreaId, -1, 0, 0),
            new(OtherInsideMapId, 4, -18, SubAreaId, -1, 0, 0),
        ];
        SubArea[] subAreas = [new(SubAreaId, 0, 1, 10, SubArea.NoZaap, true, 0, 2, 0, 1)];

        // The zaaps of the three maps outside, one the client leaves unactivated, and one on a map the graph does not hold.
        Waypoint[] waypoints = [new(EastZaapId, EastMapId, SubAreaId, true), new(NorthZaapId, NorthMapId, SubAreaId, true), new(InsideZaapId, InsideMapId, SubAreaId, false), new(AwayZaapId, AwayZaapMapId, SubAreaId, true), new(MapZaapId, MapId, SubAreaId, true)];

        return new WorldAtlas(positions, subAreas, new[] { new Area(1, 0, 0) }, waypoints, new[] { Ash, Chestnut }, new[] { LarvaId });
    }

    /// <summary>A game connection, its first request presenting a ticket the connection phase gave an account, or none.</summary>
    public TestConnection Connect(GameAccount? account)
    {
        var id = $"g{_connections.Count + 1}";
        var ticket = $"ticket-of-{id}";
        var fake = new FakeRelayConnection(id, RelayRoute.Game);
        var connection = new TestConnection(fake, _decoder.Intercept(fake)!, Translation);

        if (account is not null)
            _accounts.Remember(ticket, account);

        _connections.Add(connection);
        connection.Client(new AuthenticationRequest { Ticket = ticket, Language = "fr" });

        return connection;
    }

    /// <summary>A connection of the account that chose the character, on a map, standing on a cell, the map drawn: the bot playing it.</summary>
    public async Task<(TestConnection Connection, BotActor Bot)> EnterAsync(int cell, long mapId = MapId, GameAccount? account = null)
    {
        var connection = Connect(account ?? Account);

        connection.Server(Chosen());
        Assert.True(Bots.TryGet(Key, out var bot));
        connection.Server(new MapCurrentEvent { MapId = mapId });
        connection.Server(Information(cell, mapId));
        await bot.ProcessedAsync();

        // The client has drawn the map: the bot's requests go at once.
        Time.Advance(BotDelays.Measured.Display);

        return (connection, bot);
    }

    /// <summary>A connection of another account, choosing another character, on a map, standing on a cell, the map drawn: the bot playing it, as a group's members are (D437).</summary>
    public async Task<(TestConnection Connection, BotActor Bot)> EnterAsync(int cell, long mapId, GameAccount account, long characterId, string name, int level = 200)
    {
        ArgumentNullException.ThrowIfNull(account);

        var connection = Connect(account);

        connection.Server(Chosen(characterId, name, level));
        Assert.True(Bots.TryGet(new CharacterKey(account.Id, characterId), out var bot));
        connection.Server(new MapCurrentEvent { MapId = mapId });
        connection.Server(Information(cell, mapId, characterId));
        await bot.ProcessedAsync();
        Time.Advance(BotDelays.Measured.Display);

        return (connection, bot);
    }

    /// <summary>The first step of the path from where the bot's character stands to a map.</summary>
    public WorldStep StepTo(BotActor bot, long mapId)
    {
        var pathfinder = new WorldPathfinder(World.Graph, World.Atlas);
        var state = bot.State;

        Assert.True(pathfinder.TryGetVertex(Maps.Get(state.MapId!.Value), state.Cell!.Value, out var vertex));
        Assert.True(pathfinder.TryFind(vertex, new HashSet<long> { mapId }, new WorldPathRules { Facts = new CriterionFacts { Subscribed = true } }, out var path));

        return path.Steps[0];
    }

    /// <summary>Moves the clock a step at a time until a condition holds, whenever the delays it waits for started.</summary>
    /// <param name="condition">What is waited for.</param>
    /// <param name="step">How far the clock moves each time: shorter than any delay that must not pass once the condition holds.</param>
    /// <remarks>
    /// A delay starts on the bot's thread a moment after what the test sees: a wait registers its timer once the step before
    /// it is journaled, the pause between steps once the step's count went up. Moved once, the clock can move before the
    /// timer exists, which then waits a whole delay that never comes.
    /// </remarks>
    public async Task AdvanceUntilAsync(Func<bool> condition, TimeSpan step)
    {
        var deadline = DateTime.UtcNow + Polling.Deadline;

        while (!condition())
        {
            Assert.True(DateTime.UtcNow < deadline, "The condition did not hold in time.");
            Time.Advance(step);
            await Task.Delay(5, TestContext.Current.CancellationToken);
        }
    }

    public async ValueTask DisposeAsync()
    {
        await Bots.DisposeAsync();

        foreach (var connection in _connections)
            connection.Dispose();

        _logs.Dispose();
        _pack.Dispose();
        _directory.Dispose();
    }
}
