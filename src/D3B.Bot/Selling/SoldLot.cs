namespace D3B.Bot.Selling;

/// <summary>A lot of the character's the seller saw sold (D687).</summary>
/// <param name="At">When it was seen gone.</param>
/// <param name="ServerId">The game server the character plays on; 0 when not known.</param>
/// <param name="ItemId">The item.</param>
/// <param name="Quantity">The lot's size.</param>
/// <param name="Price">The lot's price, before the marketplace's tax.</param>
public sealed record SoldLot(DateTimeOffset At, int ServerId, int ItemId, int Quantity, long Price);
