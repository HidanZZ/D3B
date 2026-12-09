namespace D3B.Bot.Crafting;

/// <summary>Lots of one size bought together on the marketplace (D623).</summary>
/// <param name="Size">The lot's size: 1, 10, 100 or 1,000.</param>
/// <param name="Count">How many lots of that size.</param>
/// <param name="Price">The price of one lot, in kamas.</param>
public readonly record struct LotPurchase(int Size, int Count, long Price)
{
    /// <summary>Gets how many items the lots hold.</summary>
    public long Units => (long)Size * Count;

    /// <summary>Gets what the lots cost together.</summary>
    public long Cost => Price * Count;
}
