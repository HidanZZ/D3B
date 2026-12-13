using D3B.Bot.Selling;

namespace D3B.Bot.Tests.Selling;

/// <summary>The seller's prices: 1 kama under the competitor, never under the floor, never for a tax it would not earn back (D687).</summary>
public sealed class SellerPricingTests
{
    [Theory]
    [InlineData(25_999, 520)]
    [InlineData(61_870, 1_237)]
    [InlineData(84_990, 1_700)]
    [InlineData(20_980, 420)]
    [InlineData(915_340, 18_307)]
    public void TheTaxIsTwoPercentOfTheNewPriceRoundedAsTheServerTookIt(long price, long tax)
    {
        Assert.Equal(tax, SellerPricing.Tax(price, 2));
    }

    [Fact]
    public void ALotPutOnSaleWithNoCompetitorIsPricedByTheCheapestUnitOfTheOtherLotsNeverUnderTheFloor()
    {
        Assert.Equal(26_880, SellerPricing.ListingPrice(null, 0, 268.8, 100, 25_000));
        Assert.Equal(30_000, SellerPricing.ListingPrice(null, 0, 268.8, 100, 30_000));
        Assert.Null(SellerPricing.ListingPrice(null, 0, 0, 100, 25_000));
    }
}
