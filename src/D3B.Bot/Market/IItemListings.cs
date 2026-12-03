namespace D3B.Bot.Market;

/// <summary>The equipment items' objects the marketplaces last listed, of the server <see cref="IItemPrices"/> gives, kept across runs (D618).</summary>
public interface IItemListings
{
    /// <summary>Raised with the item's id when a listing of it is recorded, on the thread that recorded it.</summary>
    event EventHandler<int>? Changed;

    /// <summary>Gets an item's last listing.</summary>
    /// <param name="itemId">The item.</param>
    /// <returns>The listing, or <see langword="null"/> when no bot or player saw one.</returns>
    ItemListing? Find(int itemId);
}
