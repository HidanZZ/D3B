namespace D3B.Bot.Market;

/// <summary>What a purchase on the marketplace did: how it ended, the lot, its price, the kamas it cost and how many came (D607).</summary>
/// <param name="Outcome">How it ended.</param>
/// <param name="ItemId">The item.</param>
/// <param name="LotSize">The lot's size.</param>
/// <param name="Price">The lot's price the marketplace listed just before, 0 when it listed none.</param>
/// <param name="Paid">The kamas the character's purse lost, 0 unless bought.</param>
/// <param name="Quantity">How many more of the item the character carries, 0 unless bought.</param>
public sealed record MarketPurchase(PurchaseOutcome Outcome, int ItemId, int LotSize, long Price, long Paid, int Quantity)
{
    /// <summary>Gets whether the lot was bought.</summary>
    public bool IsBought => Outcome is PurchaseOutcome.Bought;
}
