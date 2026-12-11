namespace D3B.Bot.Market;

/// <summary>A marketplace a trip stops at: its kind, where it may be, and the items whose prices are read there (D624).</summary>
/// <param name="Kind">The kind of marketplace.</param>
/// <param name="Maps">The maps that hold one, the nearest of which the trip goes to.</param>
/// <param name="SoldType">An item type the marketplace must sell to be the one sought.</param>
/// <param name="Items">The items whose prices are read there.</param>
/// <param name="Types">Each item's type, when known: an item of a type the marketplace does not sell is not asked.</param>
internal sealed record MarketStop(MarketplaceKind Kind, IReadOnlySet<long> Maps, int SoldType, IReadOnlyList<int> Items, IReadOnlyDictionary<int, int>? Types);
