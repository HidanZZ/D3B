using D3B.App.Localization;
using D3B.Bot.Market;

namespace D3B.App.ViewModels.Market;

/// <summary>The marketplace's prices and sales histories as the craft and farming pages read them: each lot's price, else the cheapest price of one, and their age (D598, D603).</summary>
/// <remarks>
/// <para>
/// The lots' own prices (<see cref="IItemLotPrices"/>) are read first. An item only <see cref="IItemPrices"/> knows gives its
/// cheapest lot alone, an estimate the pages flag: the other sizes may sell at other prices.
/// </para>
/// <para>
/// A page makes its figures and its rows again when <see cref="Version"/> moves, which it does at most once every
/// <see cref="ShownEvery"/>: a trip records a price or a history about every half second, and a hundred items' trip drawing
/// the craft page's batch again at each kept the app's thread busy for its whole length (D603). Once a trip is over,
/// <see cref="Settle"/> shows what it read at once.
/// </para>
/// </remarks>
internal sealed class PriceBook
{
    /// <summary>How old a price may be before the pages call it stale and offer to fetch it again.</summary>
    public static readonly TimeSpan StaleAfter = TimeSpan.FromHours(24);

    /// <summary>How long at least between two moves of <see cref="Version"/> (D603).</summary>
    public static readonly TimeSpan ShownEvery = TimeSpan.FromSeconds(3);

    private readonly IItemPrices? _prices;
    private readonly IItemLotPrices? _lots;
    private readonly IItemHistory? _history;
    private readonly TimeProvider _time;
    private int _recorded;
    private int _version;
    private DateTimeOffset _shownAt = DateTimeOffset.MinValue;

    /// <summary>Initializes a new instance of the <see cref="PriceBook"/> class.</summary>
    /// <param name="prices">The cheapest prices of one, if the host keeps them.</param>
    /// <param name="lots">The lots' prices, if the host keeps them.</param>
    /// <param name="time">The clock the ages are read on.</param>
    /// <param name="history">The items' sales histories, if the host keeps them (D600).</param>
    /// <param name="listings">The equipment items' objects listed, if the host keeps them (D605).</param>
    public PriceBook(IItemPrices? prices, IItemLotPrices? lots, TimeProvider time, IItemHistory? history = null, IItemListings? listings = null)
    {
        _prices = prices;
        _lots = lots;
        _history = history;
        _time = time;

        // Recorded on a relay's thread: the pages read the version on theirs.
        if (prices is not null)
            prices.Changed += (_, _) => Interlocked.Increment(ref _recorded);

        if (history is not null)
            history.Changed += (_, _) => Interlocked.Increment(ref _recorded);

        if (listings is not null)
            listings.Changed += (_, _) => Interlocked.Increment(ref _recorded);
    }

    /// <summary>Gets a number that moves when a price, a sales history or a listing was recorded, at most once every <see cref="ShownEvery"/>, so that a page makes its figures again only then.</summary>
    /// <remarks>Read on the page's thread only: reading it is what moves it.</remarks>
    public int Version
    {
        get
        {
            var recorded = Volatile.Read(ref _recorded);
            var now = Now;

            if (recorded != _version && now - _shownAt >= ShownEvery)
            {
                _version = recorded;
                _shownAt = now;
            }

            return _version;
        }
    }

    /// <summary>Gets whether the host keeps any price at all.</summary>
    public bool IsAvailable => _prices is not null || _lots is not null;

    /// <summary>Gets the time now, on the book's clock.</summary>
    public DateTimeOffset Now => _time.GetUtcNow();

    /// <summary>Gets the lots on sale of an item and their whole prices.</summary>
    /// <param name="itemId">The item.</param>
    /// <returns>Its lots, or <see langword="null"/> when no price of it is known.</returns>
    public IReadOnlyList<LotPrice>? LotsOf(int itemId)
    {
        if (_lots?.LotsOf(itemId) is { Count: > 0 } lots)
            return lots;

        return _prices?.Find(itemId) is { } price ? [new LotPrice(price.LotSize, price.UnitPrice * price.LotSize)] : null;
    }

    /// <summary>Tells whether an item's lots are only the cheapest one the price of one came from.</summary>
    /// <param name="itemId">The item.</param>
    /// <returns>Whether they are an estimate.</returns>
    public bool IsEstimated(int itemId)
    {
        return _lots?.LotsOf(itemId) is not { Count: > 0 } && _prices?.Find(itemId) is not null;
    }

    /// <summary>Gets the cheapest price of one of an item: its cheapest lot's price over its size, rounded up.</summary>
    /// <param name="itemId">The item.</param>
    /// <returns>The price, or <see langword="null"/> when none is known.</returns>
    public long? UnitOf(int itemId)
    {
        if (_prices?.Find(itemId) is { } price)
            return price.UnitPrice;

        var units = (_lots?.LotsOf(itemId) ?? []).Where(lot => lot is { Size: > 0, Price: > 0 }).Select(lot => (lot.Price + lot.Size - 1) / lot.Size).ToList();

        return units.Count > 0 ? units.Min() : null;
    }

    /// <summary>Gets when an item's price was seen, the freshest of its sources.</summary>
    /// <param name="itemId">The item.</param>
    /// <returns>When, or <see langword="null"/> for an item never priced.</returns>
    public DateTimeOffset? SeenAt(int itemId)
    {
        var lots = _lots?.SeenAt(itemId);
        var price = _prices?.Find(itemId)?.SeenAt;

        return (lots, price) switch
        {
            ({ } a, { } b) => a > b ? a : b,
            _ => lots ?? price,
        };
    }

    /// <summary>Tells whether an item's price is older than <see cref="StaleAfter"/>.</summary>
    /// <param name="itemId">The item.</param>
    /// <returns>Whether it is stale; an item never priced is not.</returns>
    public bool IsStale(int itemId)
    {
        return SeenAt(itemId) is { } seen && Now - seen > StaleAfter;
    }

    /// <summary>Says how long ago an item's price was seen.</summary>
    /// <param name="localizer">The app's texts.</param>
    /// <param name="itemId">The item.</param>
    /// <returns>The age, or an empty text for an item never priced.</returns>
    public string AgeOf(Localizer localizer, int itemId)
    {
        return SeenAt(itemId) is { } seen ? Ago.Of(localizer, "PriceSeen", seen, Now) : "";
    }

    /// <summary>Gets when an item's sales history was read, on the bot's server.</summary>
    /// <param name="itemId">The item.</param>
    /// <returns>When, or <see langword="null"/> for an item whose history was never read, or when the host keeps none.</returns>
    public DateTimeOffset? HistorySeenAt(int itemId)
    {
        return _history?.Of(itemId)?.SeenAt;
    }

    /// <summary>Lets <see cref="Version"/> move at its next read, whenever it last moved: a trip is over, and what it read shows at once.</summary>
    public void Settle()
    {
        _shownAt = DateTimeOffset.MinValue;
    }
}
