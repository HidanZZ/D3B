namespace D3B.Bot.Market;

/// <summary>A trip to the runes' marketplace as it goes: where it stands, whether it buys, and the item and count of what it does there (D594, D595, D596).</summary>
/// <param name="Phase">Where it stands.</param>
/// <param name="Buys">Whether the trip buys runes, a restock's, rather than only reading their prices.</param>
/// <param name="Item">The item bought or read now, if any.</param>
/// <param name="Done">While buying, the item bought now, from 1; while reading, how many prices were asked before this one.</param>
/// <param name="Total">While buying, how many items the trip buys; while reading, how many prices it reads.</param>
/// <param name="Lot">While buying, the size of the one lot of the item bought.</param>
public sealed record MarketTripStep(MarketTripPhase Phase, bool Buys, int? Item = null, int Done = 0, int Total = 0, int Lot = 0);
