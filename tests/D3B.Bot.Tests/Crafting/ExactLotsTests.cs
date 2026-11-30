using D3B.Bot.Crafting;
using D3B.Bot.Market;

namespace D3B.Bot.Tests.Crafting;

public sealed class ExactLotsTests
{
    private static readonly LotPrice[] _everyLot = [new(1, 12), new(10, 100), new(100, 900), new(1_000, 8_000)];

    [Fact]
    public void SeventyOneIsSevenLotsOfTenAndOneOfOneNeverALotOfAHundred()
    {
        var plan = ExactLots.Split(71, _everyLot);

        Assert.NotNull(plan);
        Assert.Equal([new LotPurchase(10, 7, 100), new LotPurchase(1, 1, 12)], plan.Lots);
        Assert.Equal(712, plan.Cost);
        Assert.True(plan.IsComplete);
    }

    [Fact]
    public void AHundredIsOneLotOfAHundred()
    {
        var plan = ExactLots.Split(100, _everyLot);

        Assert.NotNull(plan);
        Assert.Equal([new LotPurchase(100, 1, 900)], plan.Lots);
        Assert.Equal(900, plan.Cost);
    }

    [Fact]
    public void OneThousandTwoHundredThirtyFourTakesEverySizeLargestFirst()
    {
        var plan = ExactLots.Split(1_234, _everyLot);

        Assert.NotNull(plan);
        Assert.Equal([new LotPurchase(1_000, 1, 8_000), new LotPurchase(100, 2, 900), new LotPurchase(10, 3, 100), new LotPurchase(1, 4, 12)], plan.Lots);
        Assert.Equal(8_000 + 1_800 + 300 + 48, plan.Cost);
    }

    [Fact]
    public void ASizeNobodySellsPassesItsShareToTheNextSmallerOne()
    {
        var plan = ExactLots.Split(171, [new(1, 12), new(100, 900), new(1_000, 8_000)]);

        Assert.NotNull(plan);
        Assert.Equal([new LotPurchase(100, 1, 900), new LotPurchase(1, 71, 12)], plan.Lots);
        Assert.Equal(900 + (71 * 12), plan.Cost);
        Assert.True(plan.IsComplete);
    }

    [Fact]
    public void WithoutALotOfOneTheRemainderIsUncoveredAndNeverBoughtLarger()
    {
        var plan = ExactLots.Split(71, [new(10, 100), new(100, 900)]);

        Assert.NotNull(plan);
        Assert.Equal([new LotPurchase(10, 7, 100)], plan.Lots);
        Assert.Equal(1, plan.Uncovered);
        Assert.False(plan.IsComplete);
    }

    [Fact]
    public void TheCheapestOfASizeListedTwiceIsKeptAndALotWithoutPriceIsLeftOut()
    {
        var plan = ExactLots.Split(20, [new(10, 120), new(10, 100), new(1, 0)]);

        Assert.NotNull(plan);
        Assert.Equal([new LotPurchase(10, 2, 100)], plan.Lots);
    }

    [Fact]
    public void NothingOnSaleGivesNoPlanAndNothingWantedAnEmptyOne()
    {
        Assert.Null(ExactLots.Split(5, []));
        Assert.Null(ExactLots.Split(5, [new(1, 0)]));

        var none = ExactLots.Split(0, _everyLot);

        Assert.NotNull(none);
        Assert.Empty(none.Lots);
        Assert.Equal(0, none.Cost);
    }
}
