using D3B.Bot.Settings;
using D3B.Bot.Smithmagic;
using static D3B.Bot.Tests.Smithmagic.Samples;

namespace D3B.Bot.Tests.Smithmagic;

/// <summary>The earlier tool's <c>BuildLinePlansTests</c>, ported.</summary>
public sealed class LinePlansTests
{
    private static readonly RuneDefinition[] _catalog = [Definition(1, 11, RuneTier.Normal, 5, 100), Definition(2, 18, RuneTier.Normal, 1, 50)];
    private static readonly RuneDefinition[] _vitality = [Definition(1, 11, RuneTier.Normal, 5, 100)];

    private static RuneLine Line(int characteristic, int floor, bool allowPa = false, LinePriority priority = LinePriority.A)
    {
        return new RuneLine { Characteristic = characteristic, Floor = floor, AllowPa = allowPa, Priority = priority };
    }

    [Fact]
    public void PlansAreBuiltFromTheTargetsAndTheRanges()
    {
        var plans = LinePlans.Build([new(11, 15, 40), new(18, 1, 2)], [Line(11, 35, allowPa: true, priority: LinePriority.B), Line(18, 2, priority: LinePriority.D)], _catalog);

        Assert.Equal(2, plans.Length);
        Assert.Equal(new LinePlan(11, 0, 15, 40, 35, AllowPa: true, Priority: LinePriority.B), plans[0]);
        Assert.Equal(new LinePlan(18, 1, 1, 2, 2, Priority: LinePriority.D), plans[1]);
    }

    [Fact]
    public void ALineToZeroIsAFixedMaximum()
    {
        var plans = LinePlans.Build([new(11, 10, 0)], [Line(11, 10)], _vitality);

        Assert.Equal((10, 10), (plans[0].NaturalMin, plans[0].NaturalMax));
    }

    [Fact]
    public void PlansKeepTheItemsOrder()
    {
        var plans = LinePlans.Build([new(18, 1, 2), new(11, 15, 40)], [Line(11, 35), Line(18, 2)], _catalog);

        Assert.Equal([18, 11], plans.Select(plan => plan.CharacteristicId));
    }

    [Fact]
    public void ATargetOfACharacteristicNoRuneRaisesIsRefused()
    {
        Assert.Throws<ArgumentException>(() => LinePlans.Build([new(11, 15, 40), new(99, 1, 10)], [Line(11, 35), Line(99, 10)], _vitality));
    }

    [Fact]
    public void EveryLineARuneRaisesNeedsATarget()
    {
        Assert.Throws<ArgumentException>(() => LinePlans.Build([new(11, 15, 40), new(18, 1, 2)], [Line(11, 35)], _catalog));
    }

    [Fact]
    public void AFloorBelowTheNaturalMinimumIsAllowed()
    {
        var plans = LinePlans.Build([new(11, 15, 40)], [Line(11, 12, priority: LinePriority.C)], _vitality);

        Assert.Equal((12, LinePriority.C), (plans[0].Floor, plans[0].Priority));
    }

    [Fact]
    public void ANegativeFloorIsRefused()
    {
        Assert.Throws<ArgumentException>(() => LinePlans.Build([new(11, 15, 40)], [Line(11, -1)], _vitality));
    }

    [Fact]
    public void AFloorAboveTheMaximumIsRefused()
    {
        Assert.Throws<ArgumentException>(() => LinePlans.Build([new(11, 15, 40)], [Line(11, 50)], _vitality));
    }

    [Fact]
    public void AMalusLineIsLeftOut()
    {
        Assert.Empty(LinePlans.Build([new(11, -1, 0)], [], _vitality));
    }

    [Fact]
    public void ARangeWhoseMinimumIsAboveItsMaximumIsRefused()
    {
        Assert.Throws<ArgumentException>(() => LinePlans.Build([new(11, 10, 5)], [Line(11, 5)], _vitality));
    }

    [Fact]
    public void ATargetTheItemLacksIsRefused()
    {
        Assert.Throws<ArgumentException>(() => LinePlans.Build([new(18, 1, 2)], [Line(11, 35)], _vitality));
    }
}
