namespace D3B.Bot.Selling;

/// <summary>What a seller does of its leading lot of an item and a size, at a check (D687).</summary>
/// <param name="Kind">What.</param>
/// <param name="Price">The lot's new price, when repriced, else the price it keeps.</param>
/// <param name="Tax">The change's tax, when repriced or judged too dear.</param>
public sealed record SellerMove(SellerMoveKind Kind, long Price = 0, long Tax = 0);
