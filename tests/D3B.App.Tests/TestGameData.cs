using D3B.Bot.Settings;
using D3B.Bot.Tests;
using D3B.Bot.Tests.Runtime;
using D3B.Bot.Tests.Settings;
using D3B.Data;
using D3B.Data.Banks;
using D3B.Data.Hints;
using D3B.Data.Icons;
using D3B.Data.Interactives;
using D3B.Data.Jobs;
using D3B.Data.Monsters;
using D3B.Data.Npcs;
using D3B.Data.Packs;
using D3B.Data.Tests;
using D3B.Data.Texts;

namespace D3B.App.Tests;

/// <summary>The game's values of a small world, named in French, English and Spanish by a pack's texts, as the app's pickers read them.</summary>
/// <remarks>
/// Its tables name what the map of <see cref="TestPlay"/> holds, as the map page names it: the tree and the door its
/// server describes, the tree's skill, which gathers, the door's, the banker, and a monster its fights meet.
/// </remarks>
internal sealed class TestGameData : IDisposable
{
    /// <summary>A monster the pack names.</summary>
    public const int Gobball = 3_271;

    /// <summary>An NPC the pack names, with the texts of its portal's dialog.</summary>
    public const int NpcId = 1_088;

    private static readonly (int Id, string French, string English, string Spanish)[] _names =
    [
        (101, "Amakna", "Amakna", "Amakna"),
        (102, "Astrub", "Astrub", "Astrub"),
        (110, "Forêt d'Amakna", "Amakna Forest", "Bosque de Amakna"),
        (111, "Collines d'Amakna", "Amakna Hills", "Colinas de Amakna"),
        (120, "Cité d'Astrub", "Astrub City", "Ciudad de Astrub"),
        (202, "Bûcheron", "Lumberjack", "Leñador"),
        (224, "Mineur", "Miner", "Minero"),
        (403, "Frêne", "Ash", "Fresno"),
        (404, "Châtaignier", "Chestnut", "Castaño"),
        (412, "Fer", "Iron", "Hierro"),
        (501, "Frêne", "Ash tree", "Fresno"),
        (502, "Porte", "Door", "Puerta"),
        (503, "Couper", "Cut", "Talar"),
        (504, "Entrer", "Enter", "Entrar"),
        (505, "Banquier", "Banker", "Banquero"),
        (506, "Bouftou", "Gobball", "Jalató"),
        (510, "Maître Anemo", "Master Anemo", "Maestro Anemo"),
        (511, "Je souhaite partir pour Astrub", "I want to leave for Astrub", "Deseo partir hacia Astrub"),
        (512, "Oui, partons", "Yes, let's go", "Sí, vamos"),
        (513, "Non, je reste", "No, I stay", "No, me quedo"),
        (514, "Bienvenue ! Souhaites-tu quitter Incarnam ?", "Welcome! Do you want to leave Incarnam?", "¡Bienvenido! ¿Quieres dejar Incarnam?"),
        (515, "Es-tu sûr de vouloir partir ?", "Are you sure you want to leave?", "¿Seguro que quieres partir?"),
        (601, "Ateliers", "Workshops", "Talleres"),
        (602, "Donjons", "Dungeons", "Mazmorras"),
        (603, "Transports", "Transports", "Transportes"),
        (611, "Zaap", "Zaap", "Zaap"),
        (612, "Garde-manger du Rat Blanc", "White Rat Larder", "Despensa de la Rata Blanca"),
        (613, "Atelier des paysans", "Farmers' Workshop", "Taller de los campesinos"),
        (614, "Bateau vers Amakna", "Boat to Amakna", "Barco hacia Amakna"),
        (701, "Vitalité", "Vitality", "Vitalidad"),
        (702, "Chance", "Chance", "Suerte"),
        (703, "PM", "MP", "PM"),
        (704, "PA", "AP", "PA"),
        (705, "Force", "Strength", "Fuerza"),
        (706, "Sagesse", "Wisdom", "Sabiduría"),
        (707, "Agilité", "Agility", "Agilidad"),
        (708, "Intelligence", "Intelligence", "Inteligencia"),
        (709, "Dommages", "Damage", "Daños"),
        (710, "Critique", "Critical", "Crítico"),
        (711, "Portée", "Range", "Alcance"),
        (712, "Initiative", "Initiative", "Iniciativa"),
        (713, "Prospection", "Prospecting", "Prospección"),
        (1_001, "Amulette", "Amulet", "Amuleto"),
        (1_009, "Anneau", "Ring", "Anillo"),
        (1_201, "Panoplie de Padgref", "Padgref Set", "Set de Padgref"),
        (1_519, "Rune Fo", "Str Rune", "Runa Fu"),
        (1_521, "Rune Sa", "Wis Rune", "Runa Sa"),
        (1_522, "Rune Ine", "Int Rune", "Runa Int"),
        (1_523, "Rune Vi", "Vi Rune", "Runa Vi"),
        (1_524, "Rune Age", "Agi Rune", "Runa Agi"),
        (1_525, "Rune Cha", "Cha Rune", "Runa Sue"),
        (1_545, "Rune Pa Fo", "Pa Str Rune", "Runa Pa Fu"),
        (1_546, "Rune Pa Sa", "Pa Wis Rune", "Runa Pa Sa"),
        (1_547, "Rune Pa Ine", "Pa Int Rune", "Runa Pa Int"),
        (1_548, "Rune Pa Vi", "Pa Vi Rune", "Runa Pa Vi"),
        (1_550, "Rune Pa Cha", "Pa Cha Rune", "Runa Pa Sue"),
        (1_551, "Rune Pa Age", "Pa Agi Rune", "Runa Pa Agi"),
        (1_554, "Rune Ra Vi", "Ra Vi Rune", "Runa Ra Vi"),
        (1_556, "Rune Ra Cha", "Ra Cha Rune", "Runa Ra Sue"),
        (1_557, "Rune Ga Pa", "Ga AP Rune", "Runa Ga PA"),
        (1_558, "Rune Ga Pme", "Ga MP Rune", "Runa Ga PM"),
        (2_111, "#1{{~1~2 à }}#2 PA", "#1{{~1~2 to }}#2 AP", "#1{{~1~2 a }}#2 PA"),
        (2_112, "#1{{~1~2 à }}#2 Dommages", "#1{{~1~2 to }}#2 Damage", "#1{{~1~2 a }}#2 Daños"),
        (2_115, "#1{{~1~2 à }}#2% Critique", "#1{{~1~2 to }}#2% Critical", "#1{{~1~2 a }}#2% Crítico"),
        (2_117, "#1{{~1~2 à }}#2 Portée", "#1{{~1~2 to }}#2 Range", "#1{{~1~2 a }}#2 Alcance"),
        (2_118, "#1{{~1~2 à }}#2 Force", "#1{{~1~2 to }}#2 Strength", "#1{{~1~2 a }}#2 Fuerza"),
        (2_119, "#1{{~1~2 à }}#2 Agilité", "#1{{~1~2 to }}#2 Agility", "#1{{~1~2 a }}#2 Agilidad"),
        (2_123, "#1{{~1~2 à }}#2 Chance", "#1{{~1~2 to }}#2 Chance", "#1{{~1~2 a }}#2 Suerte"),
        (2_124, "#1{{~1~2 à }}#2 Sagesse", "#1{{~1~2 to }}#2 Wisdom", "#1{{~1~2 a }}#2 Sabiduría"),
        (2_125, "#1{{~1~2 à }}#2 Vitalité", "#1{{~1~2 to }}#2 Vitality", "#1{{~1~2 a }}#2 Vitalidad"),
        (2_126, "#1{{~1~2 à }}#2 Intelligence", "#1{{~1~2 to }}#2 Intelligence", "#1{{~1~2 a }}#2 Inteligencia"),
        (2_128, "#1{{~1~2 à }}#2 PM", "#1{{~1~2 to }}#2 MP", "#1{{~1~2 a }}#2 PM"),
        (2_174, "#1{{~1~2 à }}#2 Initiative", "#1{{~1~2 to }}#2 Initiative", "#1{{~1~2 a }}#2 Iniciativa"),
        (2_176, "#1{{~1~2 à }}#2 Prospection", "#1{{~1~2 to }}#2 Prospecting", "#1{{~1~2 a }}#2 Prospección"),
        (7_433, "Rune Cri", "Cri Rune", "Runa Cri"),
        (7_435, "Rune Do", "Dam Rune", "Runa Da"),
        (7_438, "Rune Po", "Ran Rune", "Runa Al"),
        (7_448, "Rune Ini", "Ini Rune", "Runa Ini"),
        (7_449, "Rune Pa Ini", "Pa Ini Rune", "Runa Pa Ini"),
        (7_451, "Rune Prospe", "Prospe Rune", "Runa Prospe"),
        (8_253, "Amulette en Mousse", "Moss Amulet", "Amuleto de Musgo"),
        (9_000, "Anneau du Meulou", "Meulou Ring", "Anillo del Meulou"),
        (9_001, "Anneau de Padgref", "Padgref Ring", "Anillo de Padgref"),
        (10_057, "Rune Pa Prospe", "Pa Prospe Rune", "Runa Pa Prospe"),
        (52_011, "Donjon des Bouftous", "Gobball Dungeon", "Mazmorra de los Jalatós"),
    ];

    private static readonly int[] _hintPictures = [311, 410, 422];

    private readonly TemporaryDirectory _directory = new();
    private readonly GamePack _pack;

    public GameReferences References { get; init; } = TestReferences.Game();

    public GameTexts Texts { get; }

    public GameTables Tables { get; }

    public TestGameData()
    {
        var path = _directory.Combine("texts.pack");
        var info = new PackInfo { ClientVersion = TestInstall.Version, Fingerprint = "0123456789abcdef", ExtractorVersion = "0.0.0-test" };

        using (var stream = File.Create(path))
        using (var writer = new PackWriter(stream, info, 3))
        {
            writer.Add(TextTable.EntryName(TextLanguages.French), new TextTable(TextLanguages.French, [.. _names.Select(name => name.Id)], [.. _names.Select(name => name.French)]));
            writer.Add(TextTable.EntryName(TextLanguages.English), new TextTable(TextLanguages.English, [.. _names.Select(name => name.Id)], [.. _names.Select(name => name.English)]));
            writer.Add(TextTable.EntryName(TextLanguages.Spanish), new TextTable(TextLanguages.Spanish, [.. _names.Select(name => name.Id)], [.. _names.Select(name => name.Spanish)]));
            writer.Add(InteractiveCatalog.EntryName, new InteractiveCatalog(new[] { new Interactive(34, 501), new Interactive(316, 502) }));
            writer.Add(JobCatalog.EntryName, new JobCatalog(
                new[] { new Job(Job.Base, 200, Job.NoIcon), new Job(TestReferences.Lumberjack, 202, 1) },
                new[] { new Skill(TestPlay.TreeSkillId, 503, TestReferences.Lumberjack, 289, 1, 1, false), new Skill(184, 504, Job.Base, Skill.NoItem, 0, 1, false) }));
            writer.Add(BankCatalog.EntryName, new BankCatalog(Array.Empty<Bank>(), new[] { new Banker(TestPlay.BankerNpcId, 505, 0, 1) }, new[] { TestPlay.ChestReplyId }));
            writer.Add(NpcCatalog.EntryName, new NpcCatalog(
                new[] { new Npc(NpcId, 510) },
                new[] { new NpcText(36_977, 512), new NpcText(36_978, 513), new NpcText(36_979, 511) },
                new[] { new NpcText(30_637, 514), new NpcText(30_638, 515) }));
            writer.Add(HintCatalog.EntryName, new HintCatalog(
                new Hint[]
                {
                    new(1, 9, 410, 611, 1, 1, 3, 0, 0),
                    new(2, 6, 422, 612, 2, 1, 2, 0, 110),
                    new(3, 3, 311, 613, 3, 1, 1, 0, 0),
                    new(4, 9, 413, 614, 7, 2, 1, 1, 0),
                },
                new HintCategory[] { new(3, 601), new(6, 602), new(9, 603) },
                new IconTable(2, _hintPictures, Enumerable.Range(0, _hintPictures.Length * 16).Select(value => (byte)(value + 1)).ToArray())));
            writer.Add(MonsterCatalog.EntryName, new MonsterCatalog(
                new[] { new Monster { Id = Gobball, NameId = 506 } },
                ReadOnlyMemory<MonsterGrade>.Empty,
                ReadOnlyMemory<MonsterSpell>.Empty,
                ReadOnlyMemory<byte>.Empty,
                ReadOnlyMemory<MonsterRatio>.Empty,
                ReadOnlyMemory<MonsterRace>.Empty,
                ReadOnlyMemory<MonsterRace>.Empty));
            writer.Complete();
        }

        _pack = GamePack.Open(path);
        Texts = new GameTexts(_pack);
        Tables = new GameTables(_pack);
    }

    public void Dispose()
    {
        _pack.Dispose();
        _directory.Dispose();
    }
}
