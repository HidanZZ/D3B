using System.Collections.Concurrent;

namespace D3B.Bot.Market;

/// <summary>The equipment items' objects the host's bots saw listed, each server's apart, the last listing of each item kept (D605).</summary>
/// <remarks>
/// A listing is kept by server and item, as a price is (D592), and <see cref="IItemListings"/> gives those of the server
/// <see cref="ItemPrices"/> gives. One per host, which <see cref="MarketObserver"/> teaches from every listing of an
/// equipment item a marketplace sends, the player's own clicks included, and D3B's database keeps from one run to the
/// next. Safe across threads.
/// </remarks>
public sealed class ItemListings : IItemListings
{
    private readonly ItemPrices _prices;
    private readonly ConcurrentDictionary<(int ServerId, int ItemId), ItemListing> _listings = new();

    /// <summary>Initializes a new instance of the <see cref="ItemListings"/> class.</summary>
    /// <param name="prices">The prices, whose server the listings given are of.</param>
    public ItemListings(ItemPrices prices)
    {
        ArgumentNullException.ThrowIfNull(prices);

        _prices = prices;
    }

    /// <summary>Gets how many listings are known, every server's.</summary>
    public int Count => _listings.Count;

    /// <inheritdoc/>
    public event EventHandler<int>? Changed;

    /// <summary>Raised with the server and the listing when one is recorded, not when one is remembered (<see cref="Remember"/>).</summary>
    /// <remarks>Raised on the thread that recorded it, a relay's read loop: a handler must not wait.</remarks>
    public event Action<int, ItemListing>? Recorded;

    /// <inheritdoc/>
    public ItemListing? Find(int itemId)
    {
        return Find(_prices.ServerId, itemId);
    }

    /// <summary>Finds an item's last listing on a server.</summary>
    /// <param name="serverId">The server.</param>
    /// <param name="itemId">The item.</param>
    /// <returns>The listing, or <see langword="null"/> when none was seen there.</returns>
    public ItemListing? Find(int serverId, int itemId)
    {
        return _listings.TryGetValue((serverId, itemId), out var listing) ? listing : null;
    }

    /// <summary>Takes back a listing seen before, such as what the database kept, without raising <see cref="Recorded"/>.</summary>
    /// <param name="serverId">The server it was seen on.</param>
    /// <param name="listing">The listing.</param>
    public void Remember(int serverId, ItemListing listing)
    {
        ArgumentNullException.ThrowIfNull(listing);

        Keep(serverId, listing);
    }

    /// <summary>Records a listing a marketplace gave, replacing the item's unless a later one is known there.</summary>
    /// <param name="serverId">The server it was seen on.</param>
    /// <param name="listing">The listing.</param>
    /// <returns>Whether it was kept.</returns>
    public bool Record(int serverId, ItemListing listing)
    {
        ArgumentNullException.ThrowIfNull(listing);

        if (!Keep(serverId, listing))
            return false;

        Recorded?.Invoke(serverId, listing);

        if (serverId == _prices.ServerId)
            Changed?.Invoke(this, listing.ItemId);

        return true;
    }

    private bool Keep(int serverId, ItemListing listing)
    {
        var key = (serverId, listing.ItemId);

        while (true)
        {
            if (!_listings.TryGetValue(key, out var known))
            {
                if (_listings.TryAdd(key, listing))
                    return true;

                continue;
            }

            if (known.SeenAt > listing.SeenAt)
                return false;

            // Another loop may have recorded the item meanwhile: the update holds only over what was read.
            if (_listings.TryUpdate(key, listing, known))
                return true;
        }
    }
}
