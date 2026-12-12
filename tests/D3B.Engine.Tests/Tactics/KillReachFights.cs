using System.Collections.Immutable;
using D3B.Data.Effects;
using D3B.Data.Monsters;
using D3B.Data.Spells;
using D3B.Engine.Effects;
using D3B.Engine.Fights;
using D3B.Engine.Maps;
using D3B.Engine.Tactics;
using static D3B.Engine.Tests.Fights.TestFights;

namespace D3B.Engine.Tests.Tactics;

/// <summary>
/// The spells and monsters of the four deaths at full life (D652) and of the owner's loss of 2026-12-11 (D676), as the packs give
/// them at the grades fought, and the Forgelance that died to them: the spells that kill outright, the pull that brings a target
/// to one, the summon that brings one, the self-buff and the dash that bring a Glutin malfaisant to its blows, and the
/// Forgelance's Fer Rouge and Vajra, which teleported it there.
/// </summary>
internal static class KillReachFights
{
    public const int FerRouge = 23756;
    public const int Vajra = 23829;
    public const int Maelstrom = 23747;
    public const int Infantophagie = 2792;
    public const int AspirNenfan = 882;
    public const int Engluement = 287;
    public const int CadeauExplosif = 893;
    public const int InvocationDeCadob = 24803;
    public const int SurpriseDrainante = 2775;
    public const int SurpriseEmpoisonnante = 2776;
    public const int Sacrifice = 100;
    public const int CadobImbo = 889;
    public const int CadobOmb = 888;
    public const int CadobOnux = 887;
    public const int PapaNowel = 872;
    public const int Cadob = 906;
    public const int Boolkiroul = 851;
    public const int NamasPamouss = 852;
    public const int Ebouledeneigement = 836;
    public const int PicDeGlace = 879;
    public const int Glutin = 843;
    public const long Hidanz = 27887468897;

    // Strength, intelligence, chance, agility and power at grade 1, as the 3.8.4.8 pack gives them and the server gives them
    // in the fight from its start on (D675): the monsters strike with them.
    private static readonly Dictionary<int, (int Strength, int Intelligence, int Chance, int Agility, int Power)> _grades = new()
    {
        [PapaNowel] = (5000, 0, 0, 200, 0),
        [Cadob] = (534, 534, 534, 534, 15),
        [Glutin] = (1550, 0, 1025, 1025, 15),
        [839] = (534, 534, 534, 534, 15),
        [840] = (304, 304, 304, 304, 15),
        [845] = (304, 304, 304, 304, 15),
        [869] = (534, 534, 534, 534, 15),
        [880] = (0, 0, 0, 2000, 0),
        [2622] = (304, 304, 304, 304, 15),
        [3109] = (0, 200, 0, 200, 15),
    };

    /// <summary>Gets the spells, each of grade 1, its level's id its spell's ten times and one.</summary>
    public static SpellCatalog Spells { get; } = Catalog();

    /// <summary>Gets the tactics over <see cref="Spells"/> and the Cadob's three summons.</summary>
    public static FightTactics KillTactics { get; } = new(Spells, States(), Effects(), Monsters());

    /// <summary>
    /// Fer Rouge: 3 AP, range 0 to 5, once a turn, fire 30 to 34 on the enemies in a square of 1. Vajra: 4 AP, range 2 to 4 on a
    /// free cell, every third turn, the caster teleported there, then the best element's steal of 39 to 44 on the enemies in a
    /// circle of 2. Infantophagie: 1 AP, range 1, kills its target and heals its caster 500. Aspir'nenfan: 4 AP, range 2 to
    /// 60 in line and in sight, twice a turn, pulls its target 3 cells. Engluement: 2 AP, range 1 to 8 in sight, neutral 1 to
    /// 2. Cadeau explosif: 3 AP, range 0, once a turn, kills the enemies in a circle of 2 about its caster. Invocation de
    /// Cadob': 3 AP, range 1 on a free cell, once a turn, a Cadob'Imbo, a Cadob'Omb or a Cadob'Onux, a third of the time
    /// each. Surprise drainante: 4 AP, range 1, twice a turn, a fire steal of 28 to 32 in a line of 3. Surprise empoisonnante:
    /// 2 AP, range 1 to 6 in sight, water 15 to 18 as its target's turns end. Sacrifice, no spell of the pack's: 1 AP, range 0,
    /// kills in a circle of 2 about its caster only its caster. The Glutin malfaisant's, at grade 2: Boolkiroul, 3 AP, range 2
    /// to 5 in line and in sight, every other turn, earth 19 to 23 and 2 AP taken for 2 turns, then its caster dashed 4 cells to
    /// its target; Namas'Pamouss, 4 AP, range 1, twice a turn, air 31 to 35 in a cross, its target pushed 3 cells and 2 MP taken
    /// for 2 turns; Ebouledeneigement, 2 AP, range 0, every third turn, 2 MP for its caster's turn. Pic de glace, the
    /// Craqueleur's: 3 AP, range 1 to 8 in sight, twice a turn, 2 MP taken for a turn and water 22 to 26. Maelstrom, the
    /// Forgelance's: 4 AP, range 1 to 4 on a fighter, twice a turn, its caster swapped with it, then fire 32 to 36 on the
    /// enemies in a circle of 2.
    /// </summary>
    private static SpellCatalog Catalog()
    {
        string[] strings = ["a,A", "A", "C", "I", "TE"];
        const int Allies = 0, Enemies = 1, Itself = 2, AtOnce = 3, AtTurnEnds = 4;

        SpellLevel Level(int spell, int ap, int min, int range, SpellLevelProperties properties = SpellLevelProperties.None)
        {
            return new SpellLevel { Id = (spell * 10) + 1, SpellId = spell, Grade = 1, ApCost = (short)ap, MinRange = (byte)min, Range = (byte)range, StatesCriterion = SpellLevel.NoCriterion, Properties = properties };
        }

        SpellEffect Effect(int id, int min, int max, int mask, SpellZone zone, int triggers = AtOnce, float random = 0, int duration = 0)
        {
            return new SpellEffect { EffectId = (ushort)id, DiceNum = min, DiceSide = max, TargetMask = mask, Triggers = triggers, Zone = zone, Random = random, Duration = (sbyte)duration };
        }

        var point = Zone(SpellZoneShape.Point);
        (SpellLevel Level, SpellEffect[] Effects)[] written =
        [
            (Level(FerRouge, 3, 0, 5) with { MaxCastPerTurn = 1 }, [Effect(99, 30, 34, Enemies, Zone(SpellZoneShape.Square))]),
            (Level(Vajra, 4, 2, 4, SpellLevelProperties.NeedFreeCell) with { MinCastInterval = 3 }, [Effect(4, 4, 0, Allies, point), Effect(2828, 39, 44, Enemies, Zone(SpellZoneShape.Circle, 2))]),
            (Level(Infantophagie, 1, 1, 1), [Effect(141, 1, 0, Allies, point), Effect(108, 500, 0, Itself, point)]),
            (Level(AspirNenfan, 4, 2, 60, SpellLevelProperties.CastInLine | SpellLevelProperties.CastTestLos) with { MaxCastPerTurn = 2 }, [Effect(6, 3, 0, Allies, point)]),
            (Level(Engluement, 2, 1, 8, SpellLevelProperties.CastTestLos), [Effect(100, 1, 2, Allies, point)]),
            (Level(CadeauExplosif, 3, 0, 0) with { MaxCastPerTurn = 1 }, [Effect(141, 0, 0, Enemies, Zone(SpellZoneShape.Circle, 2))]),
            (Level(InvocationDeCadob, 3, 1, 1, SpellLevelProperties.NeedFreeCell) with { MaxCastPerTurn = 1 },
                [Effect(181, CadobImbo, 1, Allies, point, random: 33.33f), Effect(181, CadobOmb, 1, Allies, point, random: 33.33f), Effect(181, CadobOnux, 1, Allies, point, random: 33.33f)]),
            (Level(SurpriseDrainante, 4, 1, 1) with { MaxCastPerTurn = 2 }, [Effect(94, 28, 32, Enemies, Zone(SpellZoneShape.Line, 3))]),
            (Level(Sacrifice, 1, 0, 0), [Effect(141, 0, 0, Itself, Zone(SpellZoneShape.Circle, 2))]),
            (Level(SurpriseEmpoisonnante, 2, 1, 6, SpellLevelProperties.CastTestLos | SpellLevelProperties.RangeCanBeBoosted) with { MaxCastPerTurn = 3 }, [Effect(96, 15, 18, Enemies, point, AtTurnEnds)]),
            (Level(Maelstrom, 4, 1, 4, SpellLevelProperties.NeedTakenCell) with { MaxCastPerTurn = 2 }, [Effect(8, 0, 0, Allies, point), Effect(99, 32, 36, Enemies, Zone(SpellZoneShape.Circle, 2))]),
            (Level(Boolkiroul, 3, 2, 5, SpellLevelProperties.CastInLine | SpellLevelProperties.CastTestLos) with { MinCastInterval = 1 },
                [Effect(97, 19, 23, Enemies, point), Effect(1079, 2, 0, Enemies, point, duration: 2), Effect(1042, 4, 0, Enemies, point)]),
            (Level(NamasPamouss, 4, 1, 1) with { MaxCastPerTurn = 2 },
                [Effect(98, 31, 35, Enemies, Zone(SpellZoneShape.Cross)), Effect(5, 3, 0, Enemies, point), Effect(1080, 2, 0, Enemies, point, duration: 2)]),
            (Level(Ebouledeneigement, 2, 0, 0) with { MinCastInterval = 3 }, [Effect(128, 2, 0, Itself, point, duration: 1)]),
            (Level(PicDeGlace, 3, 1, 8, SpellLevelProperties.CastTestLos) with { MaxCastPerTurn = 2, MaxCastPerTarget = 1 },
                [Effect(1080, 2, 0, Allies, point, duration: 1), Effect(96, 22, 26, Allies, point)]),
        ];
        var levels = new List<SpellLevel>();
        var effects = new List<SpellEffect>();

        // The catalog lists spells, levels and their effects in ascending order of the spells' ids.
        foreach (var (level, own) in written.OrderBy(spell => spell.Level.SpellId))
        {
            levels.Add(level with { FirstEffect = effects.Count, EffectCount = (ushort)own.Length });
            effects.AddRange(own);
        }

        Spell[] spells = [.. levels.Select((level, index) => new Spell { Id = level.SpellId, NameId = level.SpellId, FirstLevel = index, LevelCount = 1 })];

        return new SpellCatalog(spells, levels.ToArray(), levels.Select(level => level.Id).ToArray(), effects.ToArray(), Array.Empty<SpellPreviewZone>(), Array.Empty<int>(), strings,
            Array.Empty<SpellVariant>(), Array.Empty<SpellBomb>(), Array.Empty<SpellBombWall>());
    }

    private static EffectCatalog Effects()
    {
        return new EffectCatalog(new Effect[]
        {
            new(4, 0, 0, '\0', 0, -1, 0, 0, 0, 0, EffectProperties.UseInFight),
            new(5, 0, 0, '\0', 0, -1, 0, 0, 0, 0, EffectProperties.UseInFight),
            new(6, 0, 0, '\0', 0, -1, 0, 0, 0, 0, EffectProperties.UseInFight),
            new(8, 0, 0, '\0', 0, -1, 0, 0, 0, 0, EffectProperties.UseInFight),
            new(94, 0, 0, '\0', 2, 2, 0, 0, 0, 0, EffectProperties.UseInFight),
            new(96, 0, 0, '\0', 2, 3, 0, 0, 0, 0, EffectProperties.UseInFight),
            new(97, 0, 0, '\0', 2, 1, 0, 0, 0, 0, EffectProperties.UseInFight),
            new(98, 0, 0, '\0', 2, 4, 0, 0, 0, 0, EffectProperties.UseInFight),
            new(99, 0, 0, '\0', 2, 2, 0, 0, 0, 0, EffectProperties.UseInFight),
            new(100, 0, 0, '\0', 2, 0, 0, 0, 0, 0, EffectProperties.UseInFight),
            new(108, 0, 0, '\0', 2, 2, 0, 0, 0, 0, EffectProperties.UseInFight),
            new(128, 0, JudgeTurns.MovementPoints, '+', 0, -1, 0, 0, 0, 0, EffectProperties.UseInFight),
            new(141, 0, 0, '\0', 0, -1, 0, 0, 0, 0, EffectProperties.UseInFight),
            new(181, 0, 0, '\0', 0, -1, 0, 0, 0, 0, EffectProperties.UseInFight),
            new(1042, 0, 0, '\0', 0, -1, 0, 0, 0, 0, EffectProperties.UseInFight),
            new(1079, 0, JudgeTurns.ActionPoints, '-', 0, -1, 0, 0, 0, 0, EffectProperties.UseInFight),
            new(1080, 0, JudgeTurns.MovementPoints, '-', 0, -1, 0, 0, 0, 0, EffectProperties.UseInFight),
            new(2828, 0, 0, '\0', 2, -1, 0, 0, 0, 0, EffectProperties.UseInFight),
        });
    }

    /// <summary>The Cadob's summons at grade 1: the Cadob'Imbo and the Cadob'Onux, which cast nothing here, and the Cadob'Omb, which casts Cadeau explosif.</summary>
    private static MonsterCatalog Monsters()
    {
        MonsterGrade Grade(int movement)
        {
            return new MonsterGrade { Grade = 1, Level = 180, Characteristics = new MonsterCharacteristics { ActionPoints = 10, MovementPoints = (short)movement, LifePoints = 1400 } };
        }

        const MonsterProperties Plays = MonsterProperties.CanPlay | MonsterProperties.CanMove | MonsterProperties.CanTackle | MonsterProperties.UseSummonSlot;
        Monster[] monsters =
        [
            new Monster { Id = CadobOnux, Properties = Plays, FirstGrade = 0, GradeCount = 1, FirstSpell = 0, SpellCount = 0 },
            new Monster { Id = CadobOmb, Properties = Plays, FirstGrade = 1, GradeCount = 1, FirstSpell = 0, SpellCount = 1 },
            new Monster { Id = CadobImbo, Properties = Plays, FirstGrade = 2, GradeCount = 1, FirstSpell = 1, SpellCount = 0 },
        ];

        return new MonsterCatalog(monsters, new[] { Grade(2), Grade(1), Grade(4) }, new[] { new MonsterSpell(CadeauExplosif, 0, 1) }, new byte[] { 1 }, Array.Empty<MonsterRatio>(),
            Array.Empty<MonsterRace>(), Array.Empty<MonsterRace>());
    }

    /// <summary>Gets a level of <see cref="Spells"/> by its spell.</summary>
    public static SpellLevel LevelOf(int spell)
    {
        Assert.True(Spells.TryGetLevel((spell * 10) + 1, out var level));

        return level;
    }

    /// <summary>Gets the Forgelance « Hidanz » at level 199, its life full, of team 0.</summary>
    public static Combatant Forgelance(int cell, int actionPoints, int movementPoints)
    {
        return new Combatant
        {
            Id = Hidanz,
            Team = 0,
            Cell = cell,
            ActionPoints = actionPoints,
            MovementPoints = movementPoints,
            BreedId = 20,
            Level = 199,
            Life = 3982,
            MaxLife = 3982,
            Characteristics = ImmutableSortedDictionary<int, int>.Empty.Add(FightCharacteristic.Strength, 900).Add(FightCharacteristic.Intelligence, 900),
        };
    }

    /// <summary>Gets a monster of team 1, which moves, tackles and may be pushed, with its grade's primary characteristics and power.</summary>
    public static Combatant Monster(long id, int monster, int cell, int life, int actionPoints, int movementPoints, long? summoner = null)
    {
        var (strength, intelligence, chance, agility, power) = _grades.GetValueOrDefault(monster);
        var characteristics = ImmutableSortedDictionary.CreateRange(new Dictionary<int, int>
        {
            [FightCharacteristic.Strength] = strength,
            [FightCharacteristic.Intelligence] = intelligence,
            [FightCharacteristic.Chance] = chance,
            [FightCharacteristic.Agility] = agility,
            [FightCharacteristic.Power] = power,
        });

        return Enemy(id, cell) with { MonsterId = monster, MonsterProperties = MonsterProperties.CanPlay | MonsterProperties.CanMove | MonsterProperties.CanTackle | MonsterProperties.CanBePushed, Grade = 1, Life = life, MaxLife = life, ActionPoints = actionPoints, MovementPoints = movementPoints, SummonerId = summoner, Level = 150, Characteristics = characteristics };
    }

    /// <summary>Gets what the AI knows: the spells each fighter casts, none for those not listed.</summary>
    public static FightKnowledge Knowledge(ImaginedFight fight, params (long Id, int[] Spells)[] casters)
    {
        var spells = ImmutableDictionary<long, ImmutableArray<SpellLevel>>.Empty;

        foreach (var fighter in fight.Fighters)
            spells = spells.SetItem(fighter.Id, []);

        foreach (var (id, known) in casters)
            spells = spells.SetItem(id, [.. known.Select(LevelOf)]);

        return new FightKnowledge { Spells = spells };
    }

    /// <summary>Gets the fight as the fighter playing's turn ends, its plan played out.</summary>
    public static ImaginedFight End(ImaginedFight fight, TurnPlan plan)
    {
        foreach (var action in plan.Actions)
        {
            if (action.Kind is TacticActionKind.Walk)
            {
                var left = KillTactics.Moves.Reachable(fight.Map, fight.Fighters, fight.Actor)[action.Cell];

                fight = KillTactics.Imagination.Walked(fight, action.Cell, left);
            }
            else
            {
                Assert.True(Spells.TryGetLevel(action.LevelId, out var level));
                fight = KillTactics.Imagination.Cast(fight, level, action.Cell);
            }
        }

        return fight;
    }

    /// <summary>Gets whether a cell lies within a distance of another, as the cells of an open map are walked.</summary>
    public static bool Within(int cell, int other, int distance)
    {
        return MapGeometry.Distance(cell, other) <= distance;
    }
}
