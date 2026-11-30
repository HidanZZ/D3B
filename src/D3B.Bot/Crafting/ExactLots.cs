using D3B.Bot.Market;

namespace D3B.Bot.Crafting;

/// <summary>Buys exactly a quantity of an item in the whole lots the marketplace sells, the largest first (D598).</summary>
/// <remarks>
/// The player's rule: never more than needed. The quantity is split by the lots on sale, largest to smallest: 71 is 7 lots of
/// 10 and 1 of 1, never a lot of 100. A size nobody sells passes its share to the next smaller one; what no lot of 1 is left
/// to cover stays uncovered, and the item is not fully priced.
/// </remarks>
public static class ExactLots
{
    /// <summary>Splits a quantity into the lots on sale, the largest first.</summary>
    /// <param name="quantity">The quantity wanted.</param>
    /// <param name="lots">The lots on sale, each its size and whole price; those of no size or no price are left out, the cheapest kept of a size listed twice.</param>
    /// <returns>The lots, with what none covers; an empty plan for nothing wanted; <see langword="null"/> when no lot is on sale.</returns>
    public static LotPlan? Split(int quantity, IReadOnlyList<LotPrice> lots)
    {
        ArgumentNullException.ThrowIfNull(lots);
        ArgumentOutOfRangeException.ThrowIfNegative(quantity);

        var sold = lots.Where(lot => lot is { Size: > 0, Price: > 0 }).GroupBy(lot => lot.Size).Select(same => same.MinBy(lot => lot.Price)).OrderByDescending(lot => lot.Size).ToList();

        if (sold.Count == 0)
            return null;

        var taken = new List<LotPurchase>();
        var left = quantity;

        foreach (var lot in sold)
        {
            var count = left / lot.Size;

            if (count == 0)
                continue;

            taken.Add(new LotPurchase(lot.Size, count, lot.Price));
            left -= count * lot.Size;
        }

        return new LotPlan(quantity, [.. taken]) { Uncovered = left };
    }
}
