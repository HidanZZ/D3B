using D3B.Bot.Farming;
using D3B.Data.Monsters;

namespace D3B.Bot.Tests.Farming;

public sealed class DropRatesTests
{
    [Fact]
    public void TheChanceIsThePercentageTimesTheProspectingOverAHundredTimesTheBonus()
    {
        Assert.Equal(0.20, DropRates.Chance(10, 200, 0, 0), 9);
        Assert.Equal(0.15, DropRates.Chance(10, 100, 50, 0), 9);
        Assert.Equal(0.036, DropRates.Chance(3, 120, 0, 100), 9);
    }

    [Fact]
    public void AProspectingUnderTheThresholdNeverDrops()
    {
        Assert.Equal(0, DropRates.Chance(50, 99, 0, 100));
        Assert.Equal(0.5, DropRates.Chance(50, 100, 0, 100), 9);
    }

    [Fact]
    public void TheChanceIsAtMostCertain()
    {
        Assert.Equal(1, DropRates.Chance(80, 200, 0, 0));
        Assert.Equal(1, DropRates.Chance(60, 100, 100, 0));
    }

    [Fact]
    public void TheExpectedCountIsTheFightsTimesTheChanceBoundedByTheMostAFightDrops()
    {
        Assert.Equal(200, DropRates.Expected(0.2, 1_000, 0), 9);
        Assert.Equal(1_000, DropRates.Expected(1, 1_000, 1), 9);
        Assert.Equal(1_000, DropRates.Expected(1, 1_000, 0), 9);
    }

    [Fact]
    public void ThePercentageIsTheGradesAverageUnlessAGradeIsChosenTheLastForOneAbove()
    {
        var drop = new MonsterDrop(1, 2, [10, 20, 30, 40, 50], 0, 0, false);

        Assert.Equal(30, DropRates.PercentOf(drop, null), 9);
        Assert.Equal(10, DropRates.PercentOf(drop, 1), 9);
        Assert.Equal(50, DropRates.PercentOf(drop, 9), 9);
        Assert.Equal(0, DropRates.PercentOf(new MonsterDrop(1, 2, [], 0, 0, false), null));
    }
}
