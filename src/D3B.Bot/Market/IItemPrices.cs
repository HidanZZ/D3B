namespace D3B.Bot.Market;

/// <summary>The items' marketplace prices the bots saw, freshest first, kept across runs (D592).</summary>
public interface IItemPrices
{
    /// <summary>Gets every price known, by item id.</summary>
    IReadOnlyDictionary<int, ItemPrice> All { get; }

    /// <summary>Raised with the item's id when a price of it is recorded, on the thread that recorded it.</summary>
    event EventHandler<int>? Changed;

    /// <summary>Finds an item's freshest known price.</summary>
    /// <param name="itemId">The item's id.</param>
    /// <returns>The price, or null when no bot ever saw one.</returns>
    ItemPrice? Find(int itemId);
}
