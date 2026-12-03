using System.Collections.Concurrent;

namespace D3B.Bot.Market;

/// <summary>The items' marketplace prices the host's bots saw, each server's apart, the freshest of each item kept (D605).</summary>
/// <remarks>
/// <para>
/// Each game server has its own marketplaces, so its own prices: a price is kept by server and item. <see cref="IItemPrices"/>
/// gives those of one server, the one a character was last chosen on (<see cref="PlayOn"/>), else the one whose price was seen
/// last, as D3B's database gave them back: a player plays the bots of one server at a time, the shared contract naming none.
/// </para>
/// <para>
/// One per host, which <see cref="MarketObserver"/> teaches from every marketplace a bot browses, the player's own clicks
/// included, and D3B's database keeps from one run to the next. Safe across threads: the relay's read loops record, the app reads.
/// </para>
/// </remarks>
public sealed class ItemPrices : IItemPrices, IItemLotPrices
{
    private readonly ConcurrentDictionary<(int ServerId, int ItemId), ItemPrice> _prices = new();
    private readonly ConcurrentDictionary<(int ServerId, int ItemId), (ItemPrice Price, IReadOnlyList<LotPrice> Lots)> _lots = new();
    private readonly Lock _gate = new();
    private int _serverId;
    private DateTimeOffset _freshest = DateTimeOffset.MinValue;
    private bool _chosen;

    /// <summary>Gets the server whose prices <see cref="Find(int)"/> and <see cref="All"/> give.</summary>
    public int ServerId => Volatile.Read(ref _serverId);

    /// <summary>Gets how many prices are known, every server's.</summary>
    public int Count => _prices.Count;

    /// <inheritdoc/>
    public IReadOnlyDictionary<int, ItemPrice> All => Of(ServerId);

    /// <inheritdoc/>
    public event EventHandler<int>? Changed;

    /// <summary>Raised with the server and the price when a price is recorded, not when one is remembered (<see cref="Remember"/>).</summary>
    /// <remarks>Raised on the thread that recorded it, a relay's read loop: a handler must not wait.</remarks>
    public event Action<int, ItemPrice>? Recorded;

    /// <inheritdoc/>
    public ItemPrice? Find(int itemId)
    {
        return Find(ServerId, itemId);
    }

    /// <summary>Finds an item's freshest known price on a server.</summary>
    /// <param name="serverId">The server.</param>
    /// <param name="itemId">The item.</param>
    /// <returns>The price, or null when no bot saw one there.</returns>
    public ItemPrice? Find(int serverId, int itemId)
    {
        return _prices.TryGetValue((serverId, itemId), out var price) ? price : null;
    }

    /// <summary>Gets every price known on a server, by item.</summary>
    /// <param name="serverId">The server.</param>
    /// <returns>The prices, a copy.</returns>
    public IReadOnlyDictionary<int, ItemPrice> Of(int serverId)
    {
        return _prices.Where(pair => pair.Key.ServerId == serverId).ToDictionary(pair => pair.Key.ItemId, pair => pair.Value);
    }

    /// <inheritdoc/>
    public IReadOnlyList<LotPrice>? LotsOf(int itemId)
    {
        return FindLots(ServerId, itemId);
    }

    /// <inheritdoc/>
    public DateTimeOffset? SeenAt(int itemId)
    {
        return FindLots(ServerId, itemId) is null ? null : Find(itemId)?.SeenAt;
    }

    /// <summary>Finds the lots last listed of an item on a server, those of its freshest price (D610).</summary>
    /// <param name="serverId">The server.</param>
    /// <param name="itemId">The item.</param>
    /// <returns>The lots by ascending size, or null when its freshest price came with none.</returns>
    public IReadOnlyList<LotPrice>? FindLots(int serverId, int itemId)
    {
        // The lots go with the price they were listed with: a fresher price recorded without them leaves none.
        return _lots.TryGetValue((serverId, itemId), out var lots) && _prices.TryGetValue((serverId, itemId), out var price) && ReferenceEquals(price, lots.Price) ? lots.Lots : null;
    }

    /// <summary>Takes back a price seen before, such as what the database kept, without raising <see cref="Recorded"/>.</summary>
    /// <param name="serverId">The server it was seen on.</param>
    /// <param name="price">The price.</param>
    /// <param name="lots">The lots listed with it, by ascending size, if they were kept (D610).</param>
    /// <remarks>Until a character is chosen, the server of the freshest price remembered is the one given.</remarks>
    public void Remember(int serverId, ItemPrice price, IReadOnlyList<LotPrice>? lots = null)
    {
        ArgumentNullException.ThrowIfNull(price);

        if (Keep(serverId, price) && lots is { Count: > 0 })
            _lots[(serverId, price.ItemId)] = (price, lots);

        lock (_gate)
        {
            if (_chosen || price.SeenAt <= _freshest)
                return;

            _freshest = price.SeenAt;
            Volatile.Write(ref _serverId, serverId);
        }
    }

    /// <summary>Records a price a marketplace showed, unless a fresher one of the item is known there.</summary>
    /// <param name="serverId">The server it was seen on.</param>
    /// <param name="price">The price.</param>
    /// <param name="lots">The lots listed with it, each size's cheapest, by ascending size, if known (D610).</param>
    /// <returns>Whether it was kept.</returns>
    public bool Record(int serverId, ItemPrice price, IReadOnlyList<LotPrice>? lots = null)
    {
        ArgumentNullException.ThrowIfNull(price);

        if (!Keep(serverId, price))
            return false;

        if (lots is { Count: > 0 })
            _lots[(serverId, price.ItemId)] = (price, lots);

        Recorded?.Invoke(serverId, price);

        if (serverId == ServerId)
            Changed?.Invoke(this, price.ItemId);

        return true;
    }

    /// <summary>Gives from now on the prices of the server a character was chosen on, raising <see cref="Changed"/> for every item whose price that changes.</summary>
    /// <param name="serverId">The server.</param>
    public void PlayOn(int serverId)
    {
        int left;

        lock (_gate)
        {
            _chosen = true;
            left = _serverId;

            if (left == serverId)
                return;

            Volatile.Write(ref _serverId, serverId);
        }

        foreach (var itemId in _prices.Keys.Where(key => key.ServerId == left || key.ServerId == serverId).Select(key => key.ItemId).Distinct().ToList())
            Changed?.Invoke(this, itemId);
    }

    private bool Keep(int serverId, ItemPrice price)
    {
        var key = (serverId, price.ItemId);

        while (true)
        {
            if (!_prices.TryGetValue(key, out var known))
            {
                if (_prices.TryAdd(key, price))
                    return true;

                continue;
            }

            if (known.SeenAt > price.SeenAt)
                return false;

            // Another loop may have recorded the item meanwhile: the update holds only over what was read.
            if (_prices.TryUpdate(key, price, known))
                return true;
        }
    }
}
