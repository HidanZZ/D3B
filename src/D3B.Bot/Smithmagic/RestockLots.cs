using D3B.Bot.Market;

namespace D3B.Bot.Smithmagic;

/// <summary>Chooses the lot a restock buys a rune by (D594).</summary>
public static class RestockLots
{
    /// <summary>Chooses the lot that brings a rune to its quantity for the fewest kamas, among those within its cap.</summary>
    /// <param name="lots">The lots the marketplace sells it by, as just listed.</param>
    /// <param name="needed">How many the bags lack.</param>
    /// <param name="maxUnitPrice">The most one may cost.</param>
    /// <returns>The lot and how many of it, the smaller lot on a tie; <see langword="null"/> when none is within the cap or none is needed.</returns>
    /// <remarks>A larger lot cheaper by the one may still cost more whole than smaller ones that reach the quantity: the whole is compared.</remarks>
    public static (MarketLot Lot, int Count)? Choose(IReadOnlyList<MarketLot> lots, int needed, long maxUnitPrice)
    {
        ArgumentNullException.ThrowIfNull(lots);

        if (needed <= 0)
            return null;

        return lots
            .Where(lot => lot.Size > 0 && lot.Price > 0 && lot.Price <= maxUnitPrice * lot.Size)
            .Select(lot => (Lot: lot, Count: (needed + lot.Size - 1) / lot.Size))
            .OrderBy(choice => choice.Lot.Price * choice.Count)
            .ThenBy(choice => choice.Lot.Size)
            .Cast<(MarketLot Lot, int Count)?>()
            .FirstOrDefault();
    }
}
