using System.Collections.Immutable;
using System.Globalization;
using D3B.Protocol.Game;

namespace D3B.Bot.Market;

/// <summary>Reads an item's price out of what a marketplace lists of it (D617), an equipment item's objects with their lines (D630), and its sales out of its history (D625).</summary>
public static class MarketPrices
{
    /// <summary>Gets the lots every marketplace sells by, smallest first, which its prices list in order, as the earlier tool read them on client 3.6.</summary>
    public static IReadOnlyList<int> DefaultLotSizes { get; } = [1, 10, 100, 1000];

    /// <summary>Gets whether what a marketplace lists answers the asking of an item (D646).</summary>
    /// <param name="listed">What the marketplace lists: an item's offers, each naming the item, or none.</param>
    /// <param name="itemId">The item asked.</param>
    /// <returns>Whether its offers are the item's or, of no offer, one of the two fields naming the item and its type is the item.</returns>
    /// <remarks>Which of the two is the item is not measured on client 3.8.2.5, whose client reads neither: an offer's item is.</remarks>
    public static bool Lists(MarketItemPricesEvent listed, int itemId)
    {
        ArgumentNullException.ThrowIfNull(listed);

        return listed.Offers.Count > 0 ? listed.Offers[0].ItemId == itemId : listed.Number1 == itemId || listed.Number3 == itemId;
    }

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
                    cheapest = new ItemPrice(offer.ItemId, unit, size, seenAt);
            }
        }

        return cheapest;
    }

    /// <summary>Gets the cheapest price of each lot size a marketplace lists of an item (D622).</summary>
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

    /// <summary>Reads an equipment item's objects out of what a marketplace lists of it, each with its lines (D630).</summary>
    /// <param name="listed">What the marketplace lists of the item: its offers, each an object with its effects.</param>
    /// <param name="lotSizes">The lots the marketplace sells by, in the order the prices list them; none for <see cref="DefaultLotSizes"/>.</param>
    /// <param name="seenAt">When it listed them.</param>
    /// <returns>
    /// The listing, each offer of a price and an effect at its cheapest price of one, its effects that are numbers kept; null
    /// when no offer has an effect, as a rune's or a resource's.
    /// </returns>
    public static ItemListing? Listing(MarketItemPricesEvent listed, IReadOnlyList<int> lotSizes, DateTimeOffset seenAt)
    {
        ArgumentNullException.ThrowIfNull(listed);
        ArgumentNullException.ThrowIfNull(lotSizes);

        var lots = lotSizes.Count > 0 ? lotSizes : DefaultLotSizes;
        var objects = ImmutableArray.CreateBuilder<ListedObject>();

        foreach (var offer in listed.Offers)
        {
            if (offer.Effects.Count is 0)
                continue;

            long? cheapest = null;

            for (var index = 0; index < offer.Prices.Count && index < lots.Count; index++)
            {
                var price = offer.Prices[index];
                var size = lots[index];

                if (price <= 0 || size <= 0)
                    continue;

                var unit = (price + size - 1) / size;

                if (cheapest is null || unit < cheapest)
                    cheapest = unit;
            }

            if (cheapest is not { } unitPrice)
                continue;

            // A weapon's damage roll, a date or a signature sets another of the oneof's fields: none is a line a rune raises.
            var effects = offer.Effects.Where(effect => effect.ValueCase is ObjectEffect.ValueOneofCase.Integer).Select(effect => new ListedEffect(effect.ActionId, effect.Integer));

            objects.Add(new ListedObject(offer.Uid, unitPrice, [.. effects]));
        }

        return objects.Count > 0 ? new ItemListing(listed.Offers[0].ItemId, seenAt, objects.ToImmutable()) : null;
    }

    /// <summary>Reads an item's sales history out of a marketplace's answer (D625).</summary>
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
