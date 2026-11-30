using D3B.Bot.Market;

namespace D3B.Bot.Tests.Market;

public sealed class ItemPricesTests
{
    private static readonly DateTimeOffset _seen = new(2026, 11, 29, 14, 0, 0, TimeSpan.Zero);

    [Fact]
    public void EachServerKeepsItsOwnPricesTheChosenOnesGiven()
    {
        var prices = new ItemPrices();
        var changed = new List<int>();

        prices.Changed += (_, itemId) => changed.Add(itemId);
        prices.PlayOn(401);
        prices.Record(401, new ItemPrice(1_523, 120, 10, _seen));
        prices.Record(402, new ItemPrice(1_557, 90_000, 1, _seen));

        Assert.Equal(new ItemPrice(1_523, 120, 10, _seen), prices.Find(1_523));
        Assert.Null(prices.Find(1_557));
        Assert.Equal([1_523], prices.All.Keys);
        Assert.Equal([1_523], changed);

        prices.PlayOn(402);

        Assert.Equal(402, prices.ServerId);
        Assert.Equal(new ItemPrice(1_557, 90_000, 1, _seen), prices.Find(1_557));
        Assert.Equal([1_523, 1_523, 1_557], changed.Order());
    }

    [Fact]
    public void AnOlderPriceNeverReplacesAFresherOne()
    {
        var prices = new ItemPrices();
        var recorded = 0;

        prices.Recorded += (_, _) => recorded++;

        Assert.True(prices.Record(0, new ItemPrice(1_523, 120, 10, _seen)));
        Assert.False(prices.Record(0, new ItemPrice(1_523, 99, 1, _seen.AddMinutes(-1))));
        Assert.True(prices.Record(0, new ItemPrice(1_523, 130, 100, _seen.AddMinutes(1))));

        Assert.Equal(new ItemPrice(1_523, 130, 100, _seen.AddMinutes(1)), prices.Find(1_523));
        Assert.Equal(2, recorded);
    }

    [Fact]
    public void PricesRememberedRaiseNothingAndGiveTheServerOfTheFreshestUntilACharacterIsChosen()
    {
        var prices = new ItemPrices();
        var raised = 0;

        prices.Changed += (_, _) => raised++;
        prices.Recorded += (_, _) => raised++;
        prices.Remember(402, new ItemPrice(1_523, 900, 1, _seen));
        prices.Remember(401, new ItemPrice(1_523, 120, 10, _seen.AddDays(1)));
        prices.Remember(403, new ItemPrice(1_523, 50, 1, _seen.AddDays(-1)));

        Assert.Equal(401, prices.ServerId);
        Assert.Equal(0, raised);

        prices.PlayOn(403);
        prices.Remember(402, new ItemPrice(1_557, 1, 1, _seen.AddDays(2)));

        Assert.Equal(403, prices.ServerId);
    }

    [Fact]
    public void AnItemsLotsGoWithItsFreshestPriceOfTheChosenServer()
    {
        var prices = new ItemPrices();

        prices.PlayOn(401);
        prices.Record(401, new ItemPrice(1_523, 12, 10, _seen), [new LotPrice(1, 15), new LotPrice(10, 120)]);
        prices.Record(402, new ItemPrice(1_523, 9, 1, _seen), [new LotPrice(1, 9)]);

        Assert.Equal([new LotPrice(1, 15), new LotPrice(10, 120)], prices.LotsOf(1_523));
        Assert.Equal(_seen, prices.SeenAt(1_523));
        Assert.Null(prices.LotsOf(1_557));
        Assert.Null(prices.SeenAt(1_557));

        // A fresher price listed without its lots leaves none: lots of another listing would not match it.
        prices.Record(401, new ItemPrice(1_523, 11, 10, _seen.AddMinutes(1)));

        Assert.Null(prices.LotsOf(1_523));
        Assert.Equal([new LotPrice(1, 9)], prices.FindLots(402, 1_523));
    }
}
