using D3B.Bot.Market;

namespace D3B.Bot.Tests.Market;

/// <summary>What an item's sales history says of the marketplace's volume and prices (D613).</summary>
public sealed class ItemHistoryTests
{
    // Read at noon UTC: today is half gone, so that the month's average divides by 29.5 days and the week's by 6.5.
    private static readonly DateTimeOffset _seen = new(2026, 11, 30, 12, 0, 0, TimeSpan.Zero);

    private static readonly ItemHistory _history = new(
        1_550,
        _seen,
        [Sale(2026, 11, 29, 11, 30, 900, 50), Sale(2026, 11, 29, 15, 0, 300, 40), Sale(2026, 11, 30, 9, 0, 400, 70)],
        [Sale(2026, 10, 31, 20, 0, 50, 999), Sale(2026, 11, 10, 23, 0, 100, 2_000), Sale(2026, 11, 25, 23, 0, 200, 600), Sale(2026, 11, 29, 23, 0, 300, 300), Sale(2026, 11, 30, 11, 0, 400, 150)]);

    private static MarketSale Sale(int year, int month, int day, int hour, int minute, long price, int quantity)
    {
        return new MarketSale(new DateTimeOffset(year, month, day, hour, minute, 0, TimeSpan.Zero), price, quantity);
    }

    [Fact]
    public void TheLastDaysSalesAreTheHoursOfThe24HoursBeforeItWasRead()
    {
        // 11:30 yesterday is more than 24 hours before noon today.
        Assert.Equal(110, _history.SoldLastDay);
    }

    [Fact]
    public void TheSalesADayAreAveragedOverTheDaysGoneByTodaysHalfCountingHalf()
    {
        // The month from November 1st: 2 000 + 600 + 300 + 150 over 29.5 days; the week from the 24th: 1 050 over 6.5.
        Assert.Equal(3_050 / 29.5, _history.SoldPerDay(ItemHistory.Month), 9);
        Assert.Equal(1_050 / 6.5, _history.SoldPerDay(ItemHistory.Week), 9);
    }

    [Fact]
    public void TheSalesOfAWindowAreTheDaysItHolds()
    {
        // The craft page's batch says the counts themselves (D615): the month's 3 050, the week's 1 050.
        Assert.Equal((3_050, 1_050), (_history.Sold(ItemHistory.Month), _history.Sold(ItemHistory.Week)));
    }

    [Fact]
    public void TheAveragePriceWeighsEachDayByWhatItSold()
    {
        Assert.Equal(470_000 / 3_050.0, _history.AveragePrice(ItemHistory.Month)!.Value, 9);
        Assert.Equal(270_000 / 1_050.0, _history.AveragePrice(ItemHistory.Week)!.Value, 9);
        Assert.Null(new ItemHistory(1_550, _seen, [], []).AveragePrice(ItemHistory.Month));
    }

    [Fact]
    public void TheDaysToSellACountAreItOverTheMonthsSalesADay()
    {
        Assert.Equal(1_000 * 29.5 / 3_050, _history.DaysToSell(1_000), 9);
        Assert.Equal(0, _history.DaysToSell(0));
        Assert.Equal(double.PositiveInfinity, new ItemHistory(1_550, _seen, [], []).DaysToSell(5));
    }
}
