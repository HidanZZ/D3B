using D3B.Bot.Market;
using D3B.Protocol.Game;

namespace D3B.Bot.Tests.Market;

public sealed class MarketPricesTests
{
    private static readonly DateTimeOffset _seen = new(2026, 11, 29, 14, 0, 0, TimeSpan.Zero);

    private static MarketItemPricesEvent Listed(int itemId, params long[][] offers)
    {
        var listed = new MarketItemPricesEvent { ItemId = itemId };

        foreach (var prices in offers)
            listed.Offers.Add(new MarketOffer { Prices = { prices } });

        return listed;
    }

    [Fact]
    public void TheCheapestLotByThePriceOfOneGivesTheItemsPrice()
    {
        var price = MarketPrices.Cheapest(Listed(1_523, [150, 1_400, 13_000, 0]), MarketPrices.DefaultLotSizes, _seen);

        Assert.Equal(new ItemPrice(1_523, 130, 100, _seen), price);
    }

    [Fact]
    public void APriceOfOneIsRoundedUpAndTheSmallerLotWinsATie()
    {
        Assert.Equal(new ItemPrice(1_557, 34, 100, _seen), MarketPrices.Cheapest(Listed(1_557, [0, 0, 3_301]), MarketPrices.DefaultLotSizes, _seen));
        Assert.Equal(new ItemPrice(1_557, 10, 1, _seen), MarketPrices.Cheapest(Listed(1_557, [10, 100]), MarketPrices.DefaultLotSizes, _seen));
    }

    [Fact]
    public void EveryOfferCountsAndTheMarketplacesOwnLotsAreRead()
    {
        var price = MarketPrices.Cheapest(Listed(8_253, [5_000], [4_200], [0]), [1], _seen);

        Assert.Equal(new ItemPrice(8_253, 4_200, 1, _seen), price);
        Assert.Equal(new ItemPrice(8_253, 2_000, 5, _seen), MarketPrices.Cheapest(Listed(8_253, [5_000, 10_000]), [2, 5], _seen));
    }

    [Fact]
    public void AnItemNobodySellsHasNoPrice()
    {
        Assert.Null(MarketPrices.Cheapest(Listed(1_523), MarketPrices.DefaultLotSizes, _seen));
        Assert.Null(MarketPrices.Cheapest(Listed(1_523, [0, 0, 0, 0]), MarketPrices.DefaultLotSizes, _seen));
    }

    [Fact]
    public void EachLotSizeSoldGivesItsCheapestOffersPriceTheWholeLots()
    {
        var lots = MarketPrices.Lots(Listed(1_523, [150, 1_400, 0, 0], [140, 1_500, 13_000, 0]), MarketPrices.DefaultLotSizes);

        Assert.Equal([new LotPrice(1, 140), new LotPrice(10, 1_400), new LotPrice(100, 13_000)], lots);
        Assert.Empty(MarketPrices.Lots(Listed(1_557), MarketPrices.DefaultLotSizes));
    }
}
