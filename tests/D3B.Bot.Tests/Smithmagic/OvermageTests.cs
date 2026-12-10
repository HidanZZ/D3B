using D3B.Bot.Smithmagic;
using static D3B.Bot.Tests.Smithmagic.Samples;

namespace D3B.Bot.Tests.Smithmagic;

/// <summary>A line's target past its natural maximum, an overmage, as far as the game lets it go, and the rune that tries it (D651).</summary>
public sealed class OvermageTests
{
    private const int Critical = 18;
    private const int Vitality = 11;
    private const int Damage = 16;
    private const int CriticalRune = 7_433;

    // Boots of 3 to 5 critical hits, as the Bottes Cycloïdes roll them, 301 to 350 vitality and 4 to 5 damage; each line's
    // normal rune as client 3.8.2.5 weighs it: 10 a critical hit, 1 for 5 vitality, 20 a damage.
    private static readonly NaturalRange[] _boots = [new(Critical, 3, 5), new(Vitality, 301, 350), new(Damage, 4, 5)];

    private static readonly RuneDefinition[] _catalog =
    [
        Definition(CriticalRune, Critical, RuneTier.Normal, 1, 1000, 115),
        Definition(1_523, Vitality, RuneTier.Normal, 5, 100, 125),
        Definition(7_435, Damage, RuneTier.Normal, 1, 2000, 112),
    ];

    private static SmithmagicSetup Boots(int critical, int vitality = 340, SmithmagicRun run = SmithmagicRun.Standard)
    {
        return new SmithmagicSetup { ItemId = 14_093, Run = run, Lines = [new() { Characteristic = Critical, Floor = critical }, new() { Characteristic = Vitality, Floor = vitality }, new() { Characteristic = Damage, Floor = 5 }] };
    }

    private static int FloorOf(SmithmagicSetup setup, int characteristic)
    {
        return setup.Lines.Single(line => line.Characteristic == characteristic).Floor;
    }

    [Fact]
    public void SevenCriticalHitsOnALineOfFiveAtMostAreKeptTenBeingTheMostTheGameAllows()
    {
        var setup = Boots(7).Reconcile(_boots, _catalog);

        Assert.Equal((7, 10), (FloorOf(setup, Critical), setup.MostFloorOf(Critical, _boots, _catalog)));
    }

    [Fact]
    public void ATargetPastTheGamesLimitIsLoweredToIt()
    {
        Assert.Equal(10, FloorOf(Boots(11).Reconcile(_boots, _catalog), Critical));
    }

    [Fact]
    public void AnotherLinesOvermageCountsTowardTheLimit()
    {
        // 400 vitality weigh 80, and the critical hits past their maximum count toward it: 7 at most, 20 past it. The
        // vitality, 7 critical hits weighing 70 and their 20 past, may then go to 405, 81 of weight.
        Assert.Equal(7, Boots(7, vitality: 400).MostFloorOf(Critical, _boots, _catalog));
        Assert.Equal(405, Boots(7).MostFloorOf(Vitality, _boots, _catalog));

        var lowered = Boots(10, vitality: 400).Reconcile(_boots, _catalog);

        Assert.Equal((7, 400), (FloorOf(lowered, Critical), FloorOf(lowered, Vitality)));
    }

    [Fact]
    public void ALineWhoseMaximumAlreadyWeighsTheLimitHasNoOvermage()
    {
        Assert.Equal(5, Boots(5).MostFloorOf(Damage, _boots, _catalog));
    }

    [Fact]
    public void AnExoSetupKeepsEveryLineWithinItsMaximum()
    {
        var setup = Boots(7, run: SmithmagicRun.Exo);

        Assert.Equal((5, 5), (FloorOf(setup.Reconcile(_boots, _catalog), Critical), setup.MostFloorOf(Critical, _boots, _catalog)));
    }

    [Fact]
    public void ATargetPastTheMaximumIsTheLinesGoalUpToItThenItsOvermage()
    {
        var plans = LinePlans.Build(_boots, Boots(7).Lines, _catalog);

        Assert.Equal(new LinePlan(Critical, 0, 3, 5, 5, Overmage: 7), plans[0]);
        Assert.Null(plans[1].Overmage);
    }

    [Fact]
    public void TheOvermageRuneIsTheLinesNormalOne()
    {
        var plans = LinePlans.Build(_boots, Boots(7).Lines, _catalog);
        var action = Assert.IsType<StrategyAction>(DofusFm.ChooseOvermage(Snap([(Critical, 6), (Vitality, 340), (Damage, 5)], liveRunes: Stacks(CriticalRune)), plans[0], plans, _catalog));

        Assert.True(action.IsOvermage);
        Assert.Equal((CriticalRune, StrategyPhase.Overmage, 7), (action.RuneTemplateId, action.Phase, action.ProjectedValue));
    }

    [Fact]
    public void TheOvermageChooserIsDoneOnceTheLineReachesItsTarget()
    {
        var plans = LinePlans.Build(_boots, Boots(7).Lines, _catalog);

        Assert.IsType<StrategyDone>(DofusFm.ChooseOvermage(Snap([(Critical, 7)], liveRunes: Stacks(CriticalRune)), plans[0], plans, _catalog));
    }

    [Fact]
    public void TheOvermageChooserPausesRatherThanPassARuneTheGameWouldRefuse()
    {
        // 7 critical hits weigh 70, and 200 vitality past its maximum 40: the game refuses the rune past 101.
        var plans = LinePlans.Build(_boots, Boots(7).Lines, _catalog);
        var pause = Assert.IsType<StrategyPause>(DofusFm.ChooseOvermage(Snap([(Critical, 6), (Vitality, 550)], liveRunes: Stacks(CriticalRune)), plans[0], plans, _catalog));

        Assert.Contains("101", pause.Reason, StringComparison.Ordinal);
    }

    [Fact]
    public void TheReliquatIsKeptForTheOvermageOnceTheGoalsAreReached()
    {
        LinePlan[] lines = [new(Vitality, 0, 301, 350, 340)];
        var snapshot = Snap([(Vitality, 340)], reliquatUnits: 2_000, liveRunes: Stacks(1_523));

        Assert.IsType<StrategyAction>(DofusFm.Choose(snapshot, lines, _catalog));
        Assert.IsType<StrategyDone>(DofusFm.Choose(snapshot, lines, _catalog, keepPool: true));
    }
}
