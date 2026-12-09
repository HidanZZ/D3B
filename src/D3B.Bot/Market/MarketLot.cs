namespace D3B.Bot.Market;

/// <summary>A lot the open marketplace sells of an item: the cheapest offer's for that size, its price and the offer a purchase names (D619).</summary>
/// <param name="Size">The lot's size: 1, 10, 100 or 1000.</param>
/// <param name="Price">The lot's price, in kamas.</param>
/// <param name="Uid">The offer's own id.</param>
public sealed record MarketLot(int Size, long Price, int Uid)
{
    /// <summary>Gets what one of the lot costs, rounded up: never less than it costs.</summary>
    public long UnitPrice => (Price + Size - 1) / Size;
}
