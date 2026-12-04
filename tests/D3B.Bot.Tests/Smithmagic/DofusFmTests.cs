using D3B.Bot.Smithmagic;
using static D3B.Bot.Tests.Smithmagic.Samples;

namespace D3B.Bot.Tests.Smithmagic;

/// <summary>The earlier tool's <c>DofusFmChooserTests</c>, ported: the same inputs choose the same rune.</summary>
public sealed class DofusFmTests
{
    private static readonly RuneDefinition[] _strengthAndChance =
    [
        Definition(1, 10, RuneTier.Normal, 1, 100, effectId: 118),
        Definition(2, 10, RuneTier.Pa, 3, 300, effectId: 118),
        Definition(3, 10, RuneTier.Ra, 10, 1000, effectId: 118),
        Definition(4, 13, RuneTier.Normal, 1, 100, effectId: 123),
        Definition(5, 13, RuneTier.Pa, 3, 300, effectId: 123),
        Definition(6, 13, RuneTier.Ra, 10, 1000, effectId: 123),
    ];

    private static readonly RuneDefinition[] _strength = [.. _strengthAndChance.Take(3)];

    [Theory]
    [InlineData(1, 1557, 111, 10000)]
    [InlineData(23, 1558, 128, 9000)]
    [InlineData(19, 7438, 117, 5100)]
    [InlineData(26, 7442, 182, 3000)]
    public void TheExoChooserAppliesTheNormalRuneOfItsCharacteristic(int characteristic, int template, int effect, int weight)
    {
        var decision = DofusFm.ChooseExo(Snap([(characteristic, 0)], liveRunes: [(template, 5001, 20)]), characteristic, [Definition(template, characteristic, RuneTier.Normal, 1, weight, effect)]);
        var action = Assert.IsType<StrategyAction>(decision);

        Assert.True(action.IsExo);
        Assert.Equal((template, RuneTier.Normal), (action.RuneTemplateId, action.RuneTier));
    }

    [Fact]
    public void TheExoChooserIsDoneOnceTheLineIsPositive()
    {
        Assert.IsType<StrategyDone>(DofusFm.ChooseExo(Snap([(1, 1)]), 1, [Definition(1557, 1, RuneTier.Normal, 1, 10000, 111)]));
    }

    [Fact]
    public void TheExoChooserPausesWithoutOneStackOfItsRune()
    {
        var pause = Assert.IsType<StrategyPause>(DofusFm.ChooseExo(Snap([(1, 0)], liveRunes: []), 1, [Definition(1557, 1, RuneTier.Normal, 1, 10000, 111)]));

        Assert.Contains("unavailable", pause.Reason, StringComparison.Ordinal);
    }

    [Fact]
    public void TheExoChooserPausesWhenTheCatalogHoldsNoRuneOfItsCharacteristic()
    {
        Assert.IsType<StrategyPause>(DofusFm.ChooseExo(Snap([(123, 0)], liveRunes: [(18722, 5001, 20)]), 123, [Definition(1557, 1, RuneTier.Normal, 1, 10000, 111)]));
    }

    [Fact]
    public void TheGoalsComeByCompletionWhateverTheirOrder()
    {
        var decision = DofusFm.Choose(Snap([(10, 50), (13, 10)], liveRunes: Stacks(1, 2, 3, 4, 5, 6)), [new(10, 0, 1, 100, 100), new(13, 1, 1, 100, 100)], _strengthAndChance);

        Assert.Equal(13, Assert.IsType<StrategyAction>(decision).CharacteristicId);
    }

    [Fact]
    public void TheThresholdPassComesBeforeTheFinalGoalPass()
    {
        RuneDefinition[] catalog =
        [
            Definition(1, 11, RuneTier.Normal, 5, 100, effectId: 125),
            Definition(2, 11, RuneTier.Pa, 15, 300, effectId: 125),
            Definition(3, 11, RuneTier.Ra, 50, 1000, effectId: 125),
            Definition(4, 10, RuneTier.Normal, 1, 100, effectId: 118),
            Definition(5, 10, RuneTier.Pa, 3, 300, effectId: 118),
            Definition(6, 10, RuneTier.Ra, 10, 1000, effectId: 118),
        ];
        var decision = DofusFm.Choose(Snap([(11, 240), (10, 60)], liveRunes: Stacks(1, 2, 3, 4, 5, 6)), [new(11, 0, 1, 300, 300), new(10, 1, 1, 100, 80)], catalog);

        Assert.Equal(10, Assert.IsType<StrategyAction>(decision).CharacteristicId);
    }

    [Fact]
    public void AnOverweightGoalRuneIsSkippedForTheNextLine()
    {
        RuneDefinition[] catalog =
        [
            Definition(1, 25, RuneTier.Normal, 1, 200, effectId: 138),
            Definition(2, 25, RuneTier.Pa, 3, 600, effectId: 138),
            Definition(3, 25, RuneTier.Ra, 10, 2000, effectId: 138),
            .. _strength.Select(rune => rune with { TemplateId = rune.TemplateId + 3 }),
        ];
        var action = Assert.IsType<StrategyAction>(DofusFm.Choose(Snap([(25, 70), (10, 72)], liveRunes: Stacks(1, 2, 3, 4, 5, 6)), [new(25, 0, 55, 75, 75), new(10, 1, 55, 75, 75)], catalog));

        Assert.Equal((10, RuneTier.Ra), (action.CharacteristicId, action.RuneTier));
    }

    [Fact]
    public void AnOverweightGoalRuneIsSkippedBelowItsFloor()
    {
        RuneDefinition[] catalog =
        [
            Definition(1, 25, RuneTier.Normal, 1, 200, effectId: 138),
            Definition(2, 25, RuneTier.Pa, 3, 600, effectId: 138),
            Definition(3, 25, RuneTier.Ra, 10, 2000, effectId: 138),
        ];

        Assert.IsType<StrategyDone>(DofusFm.Choose(Snap([(25, 70)], liveRunes: Stacks(1, 2, 3)), [new(25, 0, 55, 75, 75)], catalog));
    }

    [Fact]
    public void TheOvermageCandidatesIncludeLinesAlreadyAboveTheirGoal()
    {
        RuneDefinition[] catalog = [Definition(1, 10, RuneTier.Normal, 1, 100, effectId: 118), Definition(2, 13, RuneTier.Normal, 1, 200, effectId: 123)];
        var action = Assert.IsType<StrategyAction>(DofusFm.Choose(Snap([(10, 110), (13, 80)], reliquatUnits: 0, liveRunes: Stacks(1, 2)), [new(10, 0, 1, 100, 80), new(13, 1, 1, 100, 60)], catalog));

        Assert.Equal((13, StrategyPhase.Recovery), (action.CharacteristicId, action.Phase));
    }

    [Fact]
    public void AnOverweightWisdomRuneOfTheSpecialBranchIsSkipped()
    {
        RuneDefinition[] catalog = [Definition(1, 10, RuneTier.Normal, 1, 100, effectId: 118), Definition(2, 12, RuneTier.Normal, 1, 300, effectId: 124)];

        Assert.IsType<StrategyDone>(DofusFm.Choose(Snap([(10, 110), (12, 100)], reliquatUnits: 0, liveRunes: Stacks(1, 2)), [new(10, 0, 1, 100, 100), new(12, 1, 1, 100, 50)], catalog));
    }

    [Fact]
    public void AnOverweightOvermageCandidateIsSkippedWithoutWisdom()
    {
        RuneDefinition[] catalog = [Definition(1, 10, RuneTier.Normal, 1, 100, effectId: 118), Definition(2, 12, RuneTier.Normal, 1, 300, effectId: 124)];

        Assert.IsType<StrategyDone>(DofusFm.Choose(Snap([(10, 110)], reliquatUnits: 0, liveRunes: Stacks(1, 2)), [new(10, 0, 1, 100, 100)], catalog));
    }

    [Fact]
    public void TheFirstOvermageSkipsOverweightCandidates()
    {
        RuneDefinition[] catalog =
        [
            Definition(1, 13, RuneTier.Normal, 1, 100, effectId: 123),
            Definition(2, 10, RuneTier.Normal, 1, 100, effectId: 118),
            Definition(3, 12, RuneTier.Normal, 1, 300, effectId: 124),
        ];
        LinePlan[] plans = [new(13, 0, 1, 100, 50, Ignored: true), new(10, 1, 1, 100, 100), new(12, 2, 1, 100, 50, Ignored: true)];

        Assert.IsType<StrategyDone>(DofusFm.Choose(Snap([(13, 110), (10, 110), (12, 100)], reliquatUnits: 0, liveRunes: Stacks(1, 2, 3)), plans, catalog));
    }

    [Fact]
    public void ASimpleResistanceTakesItsTierByItsEffect()
    {
        RuneDefinition[] catalog = [Definition(1, 85, RuneTier.Normal, 1, 200, effectId: 416), Definition(2, 85, RuneTier.Pa, 3, 600, effectId: 416)];

        Assert.Equal(RuneTier.Pa, Assert.IsType<StrategyAction>(DofusFm.Choose(Snap([(85, 16)], liveRunes: Stacks(1, 2)), [new(85, 0, 1, 20, 18)], catalog)).RuneTier);
    }

    [Fact]
    public void ADamageTakesItsTierByItsEffect()
    {
        RuneDefinition[] catalog = [Definition(1, 84, RuneTier.Normal, 1, 500, effectId: 414), Definition(2, 84, RuneTier.Pa, 3, 1500, effectId: 414)];

        Assert.Equal(RuneTier.Pa, Assert.IsType<StrategyAction>(DofusFm.Choose(Snap([(84, 16)], liveRunes: Stacks(1, 2)), [new(84, 0, 1, 20, 19)], catalog)).RuneTier);
    }

    [Fact]
    public void ProspectingAlwaysTakesItsPaRune()
    {
        RuneDefinition[] catalog =
        [
            Definition(1, 48, RuneTier.Normal, 1, 300, effectId: 176),
            Definition(2, 48, RuneTier.Pa, 3, 900, effectId: 176),
            Definition(3, 48, RuneTier.Ra, 10, 3000, effectId: 176),
        ];

        Assert.Equal(RuneTier.Pa, Assert.IsType<StrategyAction>(DofusFm.Choose(Snap([(48, 58)], liveRunes: Stacks(1, 2, 3)), [new(48, 0, 1, 80, 60)], catalog)).RuneTier);
    }

    [Fact]
    public void ThePoolLeftGoesByCompletionOfTheNaturalMaximum()
    {
        RuneDefinition[] catalog = [Definition(1, 10, RuneTier.Normal, 1, 100, effectId: 118), Definition(2, 13, RuneTier.Normal, 1, 100, effectId: 123)];
        var action = Assert.IsType<StrategyAction>(DofusFm.Choose(Snap([(10, 90), (13, 85)], reliquatUnits: 100, liveRunes: Stacks(1, 2)), [new(10, 0, 1, 100, 50), new(13, 1, 1, 100, 50)], catalog));

        Assert.Equal((13, StrategyPhase.Precision), (action.CharacteristicId, action.Phase));
    }

    [Fact]
    public void TheFirstGoalBelowHalfTakesTheFixedTier()
    {
        var action = Assert.IsType<StrategyAction>(DofusFm.Choose(Snap([(10, 20)], liveRunes: Stacks(1, 2, 3)), [new(10, 0, 1, 80, 60)], _strength));

        Assert.Equal((RuneTier.Pa, 2), (action.RuneTier, action.RuneTemplateId));
        Assert.Contains("DofusFM reconstruction", action.Reason, StringComparison.Ordinal);
    }

    [Fact]
    public void ATierAskedForAndNotAtHandPauses()
    {
        var pause = Assert.IsType<StrategyPause>(DofusFm.Choose(Snap([(10, 20)], liveRunes: [(1, 101, 10)]), [new(10, 0, 1, 80, 60)], [.. _strength.Take(2)]));

        Assert.Contains("pa rune", pause.Reason, StringComparison.Ordinal);
    }

    [Fact]
    public void AnOvermageIsPaidForBeforeTheGoals()
    {
        RuneDefinition[] catalog = [Definition(10, 11, RuneTier.Normal, 5, 100, effectId: 125), Definition(20, 10, RuneTier.Normal, 1, 100, effectId: 118)];
        var action = Assert.IsType<StrategyAction>(DofusFm.Choose(Snap([(10, 110), (11, 200)], liveRunes: [(10, 101, 10), (20, 102, 10)]), [new(11, 0, 1, 300, 250), new(10, 1, 1, 100, 80)], catalog));

        Assert.Equal((11, RuneTier.Normal, StrategyPhase.Recovery), (action.CharacteristicId, action.RuneTier, action.Phase));
    }

    [Fact]
    public void ThePoolLeftRestoresTheDamagesFirst()
    {
        RuneDefinition[] catalog = [Definition(40, 84, RuneTier.Normal, 1, 500, effectId: 414), Definition(10, 10, RuneTier.Normal, 1, 100, effectId: 118)];
        var action = Assert.IsType<StrategyAction>(DofusFm.Choose(Snap([(10, 90), (84, 10)], reliquatUnits: 500, liveRunes: [(10, 101, 10), (40, 102, 10)]), [new(10, 0, 1, 100, 60), new(84, 1, 1, 20, 10)], catalog));

        Assert.Equal((84, StrategyPhase.Precision), (action.CharacteristicId, action.Phase));
    }

    [Fact]
    public void ThePoolLeftTakesTheLargestTierItAffords()
    {
        var action = Assert.IsType<StrategyAction>(DofusFm.Choose(Snap([(10, 85)], reliquatUnits: 300, liveRunes: Stacks(1, 2, 3)), [new(10, 0, 1, 100, 60)], _strength));

        Assert.Equal((RuneTier.Pa, 2), (action.RuneTier, action.RuneTemplateId));
    }

    // A resistance of 10 at most, simple or in percent: each normal rune fits it, a Pa or Ra one would only go past it (D623).
    [Theory]
    [InlineData(240, 200)]
    [InlineData(210, 600)]
    public void AResistanceLineOfTenUsesItsNormalRuneOnly(int effect, int weight)
    {
        RuneDefinition[] catalog = [Definition(1, 54, RuneTier.Normal, 1, weight, effect), Definition(2, 54, RuneTier.Pa, 3, weight * 3, effect), Definition(3, 54, RuneTier.Ra, 10, weight * 10, effect)];

        Assert.Equal([1], DofusFm.UsableRunes([new(54, 0, 1, 10, 10)], catalog, null).Select(rune => rune.TemplateId));
    }

    // Vitality to 20 of 20 by its Pa rune; the Ra rune would always go past it, and an overmage is paid for by the normal rune.
    [Fact]
    public void AGoalUsesTheTierItsGoalTakesAndItsNormalRuneWhichPaysForAnOvermage()
    {
        RuneDefinition[] catalog = [Definition(1, 11, RuneTier.Normal, 5, 100, effectId: 125), Definition(2, 11, RuneTier.Pa, 15, 300, effectId: 125), Definition(3, 11, RuneTier.Ra, 50, 1000, effectId: 125)];

        Assert.Equal([1, 2], DofusFm.UsableRunes([new(11, 0, 16, 20, 20)], catalog, null).Select(rune => rune.TemplateId));
    }

    [Fact]
    public void AnIgnoredLineOrOneOfNoTargetUsesNoRune()
    {
        Assert.Empty(DofusFm.UsableRunes([new(10, 0, 1, 100, 60, Ignored: true), new(13, 1, 1, 100, 0)], _strengthAndChance, null));
    }

    [Fact]
    public void TheExosRuneComesLast()
    {
        RuneDefinition[] catalog = [.. _strength, Definition(1557, 1, RuneTier.Normal, 1, 10000, 111)];

        Assert.Equal(1557, DofusFm.UsableRunes([new(10, 0, 1, 100, 60)], catalog, 1)[^1].TemplateId);
    }
}
