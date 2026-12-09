namespace D3B.Bot.Market;

/// <summary>An item's price on the marketplace, as the server last showed it (D617).</summary>
/// <param name="ItemId">The item's id.</param>
/// <param name="UnitPrice">The cheapest price of one, in kamas: the cheapest lot's price divided by its size.</param>
/// <param name="LotSize">The size of the lot that price comes from: 1, 10, 100 or 1000.</param>
/// <param name="SeenAt">When the server showed it.</param>
public sealed record ItemPrice(int ItemId, long UnitPrice, int LotSize, DateTimeOffset SeenAt);
