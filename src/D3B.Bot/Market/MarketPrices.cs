using System.Collections.Immutable;
using System.Globalization;
using D3B.Protocol.Game;

namespace D3B.Bot.Market;

/// <summary>Reads an item's price out of what a marketplace lists of it (D592), and its sales out of its history (D600).</summary>
public static class MarketPrices
{
    /// <summary>Gets the lots every marketplace sells by, smallest first, which its prices list in order, as the earlier tool read them on client 3.6.</summary>
    public static IReadOnlyList<int> DefaultLotSizes { get; } = [1, 10, 100, 1000];

    /// <summary>Gets an item's cheapest price of one out of a marketplace's offers of it.</summary>
    /// <param name="listed">What the marketplace lists of the item: its offers, each its price by lot.</param>
    /// <param name="lotSizes">The lots the marketplace sells by, in the order the prices list them; none for <see cref="DefaultLotSizes"/>.</param>
    /// <param name="seenAt">When it listed them.</param>
    /// <returns>The price, from the lot whose price of one is the least, the smaller lot when two are as cheap; null when nobody sells it.</returns>
    /// <remarks>A lot's price of one is its price divided by its size, rounded up: what one of it costs at least, never less.</remarks>
    public static ItemPrice? Cheapest(MarketItemPricesEvent listed, IReadOnlyList<int> lotSizes, DateTimeOffset seenAt)
    {
        ArgumentNullException.ThrowIfNull(listed);
        ArgumentNullException.ThrowIfNull(lotSizes);

        var lots = lotSizes.Count > 0 ? lotSizes : DefaultLotSizes;
        ItemPrice? cheapest = null;

        foreach (var offer in listed.Offers)
        {
            for (var index = 0; index < offer.Prices.Count && index < lots.Count; index++)
            {
                var price = offer.Prices[index];
                var size = lots[index];

                // A lot nobody sells is listed at 0.
                if (price <= 0 || size <= 0)
                    continue;

                var unit = (price + size - 1) / size;

                if (cheapest is null || unit < cheapest.UnitPrice || (unit == cheapest.UnitPrice && size < cheapest.LotSize))
                    cheapest = new ItemPrice(listed.ItemId, unit, size, seenAt);
            }
        }

        return cheapest;
    }

    /// <summary>Gets the cheapest price of each lot size a marketplace lists of an item (D597).</summary>
    /// <param name="listed">What the marketplace lists of the item: its offers, each its price by lot.</param>
    /// <param name="lotSizes">The lots the marketplace sells by, in the order the prices list them; none for <see cref="DefaultLotSizes"/>.</param>
    /// <returns>Each size someone sells, by ascending size, with the price of its cheapest offer, the whole lot's.</returns>
    public static IReadOnlyList<LotPrice> Lots(MarketItemPricesEvent listed, IReadOnlyList<int> lotSizes)
    {
        ArgumentNullException.ThrowIfNull(listed);
        ArgumentNullException.ThrowIfNull(lotSizes);

        var lots = lotSizes.Count > 0 ? lotSizes : DefaultLotSizes;
        var cheapest = new SortedDictionary<int, long>();

        foreach (var offer in listed.Offers)
        {
            for (var index = 0; index < offer.Prices.Count && index < lots.Count; index++)
            {
                var price = offer.Prices[index];
                var size = lots[index];

                // A lot nobody sells is listed at 0.
                if (price <= 0 || size <= 0)
                    continue;

                if (!cheapest.TryGetValue(size, out var known) || price < known)
                    cheapest[size] = price;
            }
        }

        return [.. cheapest.Select(pair => new LotPrice(pair.Key, pair.Value))];
    }

    /// <summary>Reads an item's sales history out of a marketplace's answer (D600).</summary>
    /// <param name="itemId">The item asked.</param>
    /// <param name="answer">The answer: its sales by hour and by day.</param>
    /// <param name="seenAt">When the marketplace gave it.</param>
    /// <returns>The history, each series the oldest first; a period of another item, or whose time does not read, left out.</returns>
    public static ItemHistory History(int itemId, MarketItemHistoryEvent answer, DateTimeOffset seenAt)
    {
        ArgumentNullException.ThrowIfNull(answer);

        return new ItemHistory(itemId, seenAt, Sales(itemId, answer.Hours), Sales(itemId, answer.Days));
    }

    private static ImmutableArray<MarketSale> Sales(int itemId, IEnumerable<MarketSales> periods)
    {
        var sales = new List<MarketSale>();

        foreach (var period in periods)
        {
            // Measured: an ISO 8601 time in UTC, to the nanosecond, which the parse rounds to the tick.
            if (period.ItemId != itemId || !DateTimeOffset.TryParse(period.Time, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var time))
                continue;

            sales.Add(new MarketSale(time, period.AveragePrice, period.Quantity));
        }

        return [.. sales.OrderBy(sale => sale.Time)];
    }
}
