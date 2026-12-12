using System.Collections.Immutable;
using D3B.Data.Effects;
using D3B.Data.Monsters;
using D3B.Data.Spells;
using D3B.Engine.Effects;
using D3B.Engine.Fights;
using D3B.Engine.Tactics;
using static D3B.Engine.Tests.Fights.TestFights;

namespace D3B.Engine.Tests.Tactics;

/// <summary>A shield of the character's own, worth the life it keeps the enemies from taking and nothing of itself (D685).</summary>
public sealed class ShieldTacticsTests
{
    private const int Blow = 100;
    private const int Ward = 200;
    private const int Bite = 300;

    private static readonly SpellCatalog _spells = Catalog();
    private static readonly FightTactics _tactics = new(_spells, States(), new EffectCatalog(new Effect[]
    {
        new(97, 0, 0, '\0', 2, 1, 0, 0, 0, 0, EffectProperties.UseInFight),
        new(1040, 0, 0, '\0', 0, -1, 0, 0, 0, 0, EffectProperties.UseInFight),
    }), new MonsterCatalog(Array.Empty<Monster>(), Array.Empty<MonsterGrade>(), Array.Empty<MonsterSpell>(), Array.Empty<byte>(), Array.Empty<MonsterRatio>(), Array.Empty<MonsterRace>(), Array.Empty<MonsterRace>()));

    /// <summary>
    /// Spell 100, an earth blow of 10 to 12 on an enemy, 3 AP, range 1 to 4; spell 200, a shield of 100 on the caster for 2
    /// rounds, 3 AP, on its own cell, as a Forgelance's Phalange; spell 300, a monster's earth bite of 25 to 30, 3 AP, range 1.
    /// </summary>
    private static SpellCatalog Catalog()
    {
        string[] strings = ["A", "I", "a"];
        var point = Zone(SpellZoneShape.Point);
        SpellLevel[] levels =
        [
            new SpellLevel { Id = 1100, SpellId = Blow, Grade = 1, ApCost = 3, MinRange = 1, Range = 4, StatesCriterion = SpellLevel.NoCriterion, FirstEffect = 0, EffectCount = 1 },
            new SpellLevel { Id = 1200, SpellId = Ward, Grade = 1, ApCost = 3, MinRange = 0, Range = 0, StatesCriterion = SpellLevel.NoCriterion, FirstEffect = 1, EffectCount = 1 },
            new SpellLevel { Id = 1300, SpellId = Bite, Grade = 1, ApCost = 3, MinRange = 1, Range = 1, StatesCriterion = SpellLevel.NoCriterion, FirstEffect = 2, EffectCount = 1 },
        ];
        SpellEffect[] effects =
        [
            new SpellEffect { Uid = 1, EffectId = 97, TargetMask = 0, Triggers = 1, DiceNum = 10, DiceSide = 12, Zone = point },
            new SpellEffect { Uid = 2, EffectId = 1040, TargetMask = 2, Triggers = 1, DiceNum = 100, DiceSide = 100, Duration = 2, Zone = point },
            new SpellEffect { Uid = 3, EffectId = 97, TargetMask = 0, Triggers = 1, DiceNum = 25, DiceSide = 30, Zone = point },
        ];
        Spell[] spells = [.. levels.Select((level, index) => new Spell { Id = level.SpellId, NameId = level.SpellId, FirstLevel = index, LevelCount = 1 })];

        return new SpellCatalog(spells, levels, levels.Select(level => level.Id).ToArray(), effects, Array.Empty<SpellPreviewZone>(), Array.Empty<int>(), strings,
            Array.Empty<SpellVariant>(), Array.Empty<SpellBomb>(), Array.Empty<SpellBombWall>());
    }

    private static (ImaginedFight Fight, FightKnowledge Knowledge) Fight(Combatant actor, Combatant enemy)
    {
        var fight = new ImaginedFight { Map = Open(), Fighters = [actor, enemy], ActorId = actor.Id, Round = 1 };
        var knowledge = new FightKnowledge
        {
            Spells = ImmutableDictionary<long, ImmutableArray<SpellLevel>>.Empty.Add(actor.Id, [Level(_spells, Blow), Level(_spells, Ward)]).Add(enemy.Id, [Level(_spells, Bite)]),
        };

        return (fight, knowledge);
    }

    private static ImaginedFight Shielded(ImaginedFight fight)
    {
        return _tactics.Imagination.Cast(fight, Level(_spells, Ward), fight.Actor.Cell);
    }

    private static Combatant Biter(int life)
    {
        return Enemy(-1, Off(1, 0)) with { Life = life, MaxLife = 50, ActionPoints = 3, MovementPoints = 0 };
    }

    [Fact]
    public void AShieldNoEnemyReachesIsWorthNothing()
    {
        // The owner's report (D685): at full life the character shielded itself rather than kill the last monster. Replayed on
        // the zone's fights of 2026-12-11, a Phalange counted as life ranked the shielding plans first, and the search never
        // weighed the blows that ended the fight.
        var (fight, knowledge) = Fight(Caster() with { MovementPoints = 0 }, Biter(life: 50) with { Cell = Off(12, 0) });
        var judge = _tactics.JudgeOf(fight, knowledge, TacticWeights.Default);
        var shielded = Shielded(fight);

        Assert.Equal(100, shielded.Actor.Characteristic(FightCharacteristic.Shield));
        Assert.Equal(judge.Judge(fight), judge.Judge(shielded), 6);
    }

    [Fact]
    public void AShieldLeftOnceTheEnemiesRepliedIsWorthNothing()
    {
        // What is left of it outlives the turns the search foresees: the fight may be over by then.
        var (fight, knowledge) = Fight(Caster(), Biter(life: 50));
        var judge = _tactics.JudgeOf(fight, knowledge, TacticWeights.Default);

        Assert.Equal(judge.Standing(fight), judge.Standing(Shielded(fight)), 6);
    }

    [Fact]
    public void AShieldIsWorthTheLifeItKeepsTheBiteFromTaking()
    {
        var (fight, knowledge) = Fight(Caster() with { Life = 25, MovementPoints = 0 }, Biter(life: 50));
        var judge = _tactics.JudgeOf(fight, knowledge, TacticWeights.Default);

        Assert.True(judge.Judge(Shielded(fight)) > judge.Judge(fight));
    }

    [Fact]
    public void ACharacterTheNextBiteWouldKillShieldsItself()
    {
        // The defence that matters stays: the shield keeps the bite from killing it, which a blow on the enemy does not.
        var (fight, knowledge) = Fight(Caster() with { Life = 25, ActionPoints = 3, MovementPoints = 0 }, Biter(life: 50));

        var plan = _tactics.Plan(fight, knowledge, TacticWeights.Default, TurnSearchLimits.Default with { Budget = TimeSpan.FromSeconds(30) });

        Assert.Equal([TacticAction.Cast(Ward, 1200, Middle)], plan.Actions);
    }
}
