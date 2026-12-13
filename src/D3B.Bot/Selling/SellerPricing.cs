namespace D3B.Bot.Selling;

/// <summary>How a seller prices its lots (D687): only its cheapest lot of an item and a size leads, at 1 kama under the cheapest competitor, never under the floor, never for a tax it would not earn back.</summary>
public static class SellerPricing
{
    /// <summary>The marketplace's tax, in percent of a lot's new price, on listing and on each price change, as measured on 3.8.4.8.</summary>
    public const double MeasuredTaxPercent = 2;

    /// <summary>Gets the tax on a lot put on sale or repriced at a price.</summary>
    /// <param name="price">The lot's price.</param>
    /// <param name="percent">The marketplace's tax, in percent; <see cref="MeasuredTaxPercent"/> when it does not say.</param>
    /// <returns>The tax, rounded as the 3.8.4.8 server rounds it: to the nearest kama.</returns>
    public static long Tax(long price, double percent)
    {
        var rate = percent > 0 ? percent : MeasuredTaxPercent;

        return (long)Math.Round(price * rate / 100, MidpointRounding.AwayFromZero);
    }

    /// <summary>Decides what becomes of the leading lot.</summary>
    /// <param name="leader">The leading lot's price, or <see langword="null"/> when none is on sale.</param>
    /// <param name="cheapest">The cheapest lot of the size on the marketplace, the character's own among them; 0 when none.</param>
    /// <param name="floor">The least the lot may be priced at: the floor per unit times its size.</param>
    /// <param name="taxPercent">The tax on a price change, in percent.</param>
    /// <returns>The move.</returns>
    public static SellerMove Decide(long? leader, long cheapest, long floor, double taxPercent)
    {
        if (leader is not { } price)
            return new SellerMove(SellerMoveKind.None);

        // The marketplace's cheapest lists the character's own: at or above its lot, nobody sells under it.
        if (cheapest <= 0 || cheapest >= price)
            return new SellerMove(SellerMoveKind.Leads, price);

        var target = cheapest - 1;

        // Down to the floor only would not put the lot under the competitor, nor make its sale more likely: it waits.
        if (target < floor)
            return new SellerMove(SellerMoveKind.AtFloor, price);

        var tax = Tax(target, taxPercent);

        return tax > target - floor ? new SellerMove(SellerMoveKind.TaxOverGain, price, tax) : new SellerMove(SellerMoveKind.Reprice, target, tax);
    }

    /// <summary>Prices a new lot.</summary>
    /// <param name="leader">The price of the character's leading lot of the size, if one is on sale: the new lot joins it there.</param>
    /// <param name="cheapest">The cheapest lot of the size on the marketplace; 0 when none.</param>
    /// <param name="perUnit">The cheapest price of one, over the other sizes sold, or the item's average price; 0 when none.</param>
    /// <param name="size">The lot's size.</param>
    /// <param name="floor">The least the lot may be priced at: the floor per unit times its size.</param>
    /// <returns>The price, never under the floor; <see langword="null"/> when nothing prices it.</returns>
    public static long? ListingPrice(long? leader, long cheapest, double perUnit, int size, long floor)
    {
        if (leader is { } price)
            return Math.Max(price, floor);

        if (cheapest > 0)
            return Math.Max(cheapest - 1, floor);

        return perUnit > 0 ? Math.Max((long)Math.Ceiling(perUnit * size), floor) : null;
    }
}
