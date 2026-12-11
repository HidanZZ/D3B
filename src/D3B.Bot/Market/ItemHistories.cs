using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;

namespace D3B.Bot.Market;

/// <summary>The items' sales histories the host's bots saw, each server's apart, the last of each item kept (D627).</summary>
/// <remarks>
/// A history is kept by server and item, as a price is (D619), and <see cref="IItemHistory"/> gives those of the server
/// <see cref="ItemPrices"/> gives. One per host, which <see cref="MarketObserver"/> teaches from every history a marketplace
/// sends, the player's own clicks included, and D3B's database keeps from one run to the next. Safe across threads.
/// </remarks>
public sealed class ItemHistories : IItemHistory
{
    private readonly ItemPrices _prices;
    private readonly ConcurrentDictionary<(int ServerId, int ItemId), ItemHistory> _histories = new();

    /// <summary>Initializes a new instance of the <see cref="ItemHistories"/> class.</summary>
    /// <param name="prices">The prices, whose server the histories given are of.</param>
    public ItemHistories(ItemPrices prices)
    {
        ArgumentNullException.ThrowIfNull(prices);

        _prices = prices;
    }

    /// <summary>Gets how many histories are known, every server's.</summary>
    public int Count => _histories.Count;

    /// <inheritdoc/>
    public event EventHandler<int>? Changed;

    /// <summary>Raised with the server and the history when one is recorded, not when one is remembered (<see cref="Remember"/>).</summary>
    /// <remarks>Raised on the thread that recorded it, a relay's read loop: a handler must not wait.</remarks>
    public event Action<int, ItemHistory>? Recorded;

    /// <inheritdoc/>
    [SuppressMessage("Naming", "CA1716:Identifiers should not match keywords", Justification = "The name the farming page reads, as ILootHistory's (D627); no Visual Basic implements it.")]
    public ItemHistory? Of(int itemId)
    {
        return Find(_prices.ServerId, itemId);
    }

    /// <summary>Finds an item's last history on a server.</summary>
    /// <param name="serverId">The server.</param>
    /// <param name="itemId">The item.</param>
    /// <returns>The history, or <see langword="null"/> when no bot read one there.</returns>
    public ItemHistory? Find(int serverId, int itemId)
    {
        return _histories.TryGetValue((serverId, itemId), out var history) ? history : null;
    }

    /// <summary>Takes back a history read before, such as what the database kept, without raising <see cref="Recorded"/>.</summary>
    /// <param name="serverId">The server it was read on.</param>
    /// <param name="history">The history.</param>
    public void Remember(int serverId, ItemHistory history)
    {
        ArgumentNullException.ThrowIfNull(history);

        Keep(serverId, history);
    }

    /// <summary>Records a history a marketplace gave, replacing the item's unless a later one is known there.</summary>
    /// <param name="serverId">The server it was read on.</param>
    /// <param name="history">The history.</param>
    /// <returns>Whether it was kept.</returns>
    public bool Record(int serverId, ItemHistory history)
    {
        ArgumentNullException.ThrowIfNull(history);

        if (!Keep(serverId, history))
            return false;

        Recorded?.Invoke(serverId, history);

        if (serverId == _prices.ServerId)
            Changed?.Invoke(this, history.ItemId);

        return true;
    }

    private bool Keep(int serverId, ItemHistory history)
    {
        var key = (serverId, history.ItemId);

        while (true)
        {
            if (!_histories.TryGetValue(key, out var known))
            {
                if (_histories.TryAdd(key, history))
                    return true;

                continue;
            }

            if (known.SeenAt > history.SeenAt)
                return false;

            // Another loop may have recorded the item meanwhile: the update holds only over what was read.
            if (_histories.TryUpdate(key, history, known))
                return true;
        }
    }
}
