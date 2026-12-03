namespace D3B.Bot.Market;

/// <summary>A lot size a marketplace listed of an item, and the price of its cheapest offer, the whole lot's (D610).</summary>
/// <param name="Size">The lot's size: 1, 10, 100 or 1000.</param>
/// <param name="Price">The whole lot's price, in kamas.</param>
public readonly record struct LotPrice(int Size, long Price);
