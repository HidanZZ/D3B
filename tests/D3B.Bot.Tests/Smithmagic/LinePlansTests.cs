using D3B.Bot.Smithmagic;
using static D3B.Bot.Tests.Smithmagic.Samples;

namespace D3B.Bot.Tests.Smithmagic;

/// <summary>The earlier tool's <c>BuildLinePlansTests</c>, ported.</summary>
public sealed class LinePlansTests
{
    private static readonly RuneDefinition[] _catalog = [Definition(1, 11, RuneTier.Normal, 5, 100), Definition(2, 18, RuneTier.Normal, 1, 50)];
    private static readonly RuneDefinition[] _vitality = [Definition(1, 11, RuneTier.Normal, 5, 100)];

    private static RuneLine Line(int characteristic, int floor, bool ignored = false)
    {
        return new RuneLine { Characteristic = characteristic, Floor = floor, Ignored = ignored };
    }

    [Fact]
    public void PlansAreBuiltFromTheTargetsAndTheRanges()
    {
        var plans = LinePlans.Build([new(11, 15, 40), new(18, 1, 2)], [Line(11, 35), Line(18, 2, ignored: true)], _catalog);

        Assert.Equal(2, plans.Length);
        Assert.Equal(new LinePlan(11, 0, 15, 40, 35), plans[0]);
        Assert.Equal(new LinePlan(18, 1, 1, 2, 2, Ignored: true), plans[1]);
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
        var plans = LinePlans.Build([new(11, 15, 40)], [Line(11, 12)], _vitality);

        Assert.Equal(12, plans[0].Floor);
    }

    [Fact]
    public void ANegativeFloorIsRefused()
    {
        Assert.Throws<ArgumentException>(() => LinePlans.Build([new(11, 15, 40)], [Line(11, -1)], _vitality));
    }

    [Fact]
    public void AFloorPastTheMostTheGameLetsTheLineWeighIsRefused()
    {
        // A vitality rune of 5 weighs 1: 505 weigh 101, an overmage the game allows; 506 it refuses (D653).
        Assert.Equal(505, LinePlans.Build([new(11, 15, 40)], [Line(11, 505)], _vitality)[0].Overmage);
        Assert.Throws<ArgumentException>(() => LinePlans.Build([new(11, 15, 40)], [Line(11, 506)], _vitality));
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
