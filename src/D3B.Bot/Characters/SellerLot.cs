namespace D3B.Bot.Characters;

/// <summary>A lot of the character's on sale in the marketplace it has open to sell (D687).</summary>
/// <param name="Uid">The lot's own uid, which a price change and a withdrawal name.</param>
/// <param name="ItemId">The item.</param>
/// <param name="Quantity">How many the lot holds: one of the marketplace's lots.</param>
/// <param name="Price">The lot's price, in kamas, the whole lot's.</param>
public sealed record SellerLot(int Uid, int ItemId, int Quantity, long Price);
