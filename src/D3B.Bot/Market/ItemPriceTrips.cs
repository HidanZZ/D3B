using System.Collections.Concurrent;
using D3B.Bot.Characters;
using D3B.Bot.Runtime;
using D3B.Data;
using D3B.Data.Packs;

namespace D3B.Bot.Market;

/// <summary>Sends a character, its bot idle, through the nearest marketplace of each kind a list of items needs to read their prices, then back where it started (D610, D612).</summary>
/// <remarks>
/// The items are grouped by the kind of marketplace that sells their type (<see cref="Marketplaces.KindOf(GameTables, int, out int)"/>);
/// an item the pack lacks, or of a type no marketplace D3B saw open lists, is left out before leaving, and said. The trip is
/// one <see cref="MarketTrip"/> of a stop a kind, a behavior of the character's bot, which buys nothing and skips a marketplace
/// that fails, saying why: from a workshop with an item in it, the item comes back in the same workshop. It goes only when the
/// bot is idle, as <see cref="PriceTrips"/> does: connected, not fighting, not taken over, running no activity nor behavior.
/// Each item's sales history is asked right after its price, while the item is still followed: by <see cref="ItemFetchMode.Prices"/>
/// unless the item's on the bot's server is younger than <see cref="HistoryFreshFor"/> (D613), given the histories; by
/// <see cref="ItemFetchMode.PricesForced"/> and <see cref="ItemFetchMode.Histories"/> however recent it is, a history-only
/// trip following each item as the client does, so that the price that answers is recorded as by any trip (D614). The trip
/// asks at the pace the bots have as it leaves (<see cref="BotDelays.BetweenMarketRequests"/>), and its caller may end its
/// reading, the character then coming back with what it read (D617).
/// </remarks>
internal sealed class ItemPriceTrips : IItemPriceTrips
{
    /// <summary>How long a sales history is fresh enough that a trip does not ask it again (D613).</summary>
    public static readonly TimeSpan HistoryFreshFor = TimeSpan.FromHours(6);

    /// <summary>How long the server takes to answer a price or a history, measured in the captures (D605, D613): what <see cref="DurationOf"/> counts for each request.</summary>
    public static readonly TimeSpan AnswerTakes = TimeSpan.FromMilliseconds(60);

    private readonly Bots _bots;
    private readonly GameTables _tables;
    private readonly ItemHistories? _histories;
    private readonly Lazy<IReadOnlyDictionary<MarketplaceKind, IReadOnlySet<long>>> _marketplaces;
    private readonly ConcurrentDictionary<CharacterKey, bool> _going = new();

    public ItemPriceTrips(Bots bots, GameTables tables, ItemHistories? histories = null)
    {
        _bots = bots;
        _tables = tables;
        _histories = histories;
        _marketplaces = new Lazy<IReadOnlyDictionary<MarketplaceKind, IReadOnlySet<long>>>(() => Enum.GetValues<MarketplaceKind>().ToDictionary(kind => kind, kind => Marketplaces.Maps(tables, kind)));
    }

    public bool CanFetch(CharacterKey character, out string? whyNot)
    {
        whyNot = BlockOf(character) is { } key ? MarketTexts.Text(key).ToString() : null;

        return whyNot is null;
    }

    public TimeSpan DurationOf(int itemCount)
    {
        // Each item is asked its price, then its history: two requests, each answered, then the pace's wait.
        return itemCount * 2 * (AnswerTakes + _bots.Delays.BetweenMarketRequests);
    }

    public async Task<ItemPriceFetch> FetchAsync(CharacterKey character, IReadOnlyCollection<int> itemIds, ItemFetchMode mode, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(itemIds);

        if (BlockOf(character) is { } blocked)
            throw new InvalidOperationException(MarketTexts.Text(blocked).ToString());

        if (!_bots.TryGet(character, out var bot))
            throw new InvalidOperationException(MarketTexts.Text("BlockDisconnected").ToString());

        var (stops, unsold) = StopsOf(itemIds);

        if (stops.Count is 0)
            throw new InvalidOperationException(MarketTexts.Text("NothingSold").ToString());

        // Marked at once, so that a second ask finds the trip going before its behavior starts.
        if (!_going.TryAdd(character, true))
            throw new InvalidOperationException(MarketTexts.Text("BlockBusy").ToString());

        MarketTripResult result;
        IReadOnlyList<MarketStopSkip> skipped = [];
        var histories = 0;

        async Task<MarketTripResult> TripAsync(BotContext context, CancellationToken token)
        {
            var trip = new MarketTrip(context, mode is ItemFetchMode.Prices ? HistoryWish(context) : static _ => true, static _ => { });

            try
            {
                return await trip.RunAsync(stops, cancellationToken, token).ConfigureAwait(false);
            }
            finally
            {
                skipped = [.. trip.Skipped];
                histories = trip.Histories;
            }
        }

        try
        {
            // The caller's token ends the reading, not the behavior: the trip still leaves the marketplace and comes back.
            result = await bot.RunAsync(TripAsync, CancellationToken.None).ConfigureAwait(false);
        }
        catch (InvalidOperationException)
        {
            result = new MarketTripResult(MarketTripEnd.Busy, false, 0, itemIds.Count);
        }
        catch (BotInterruptedException)
        {
            result = new MarketTripResult(MarketTripEnd.Interrupted, true, 0, itemIds.Count);
        }
        finally
        {
            _going.TryRemove(character, out _);
        }

        return result.End is { } end ? throw new InvalidOperationException(MarketTexts.Text($"End{end}").ToString()) : new ItemPriceFetch(result.Recorded, histories, skipped, unsold);
    }

    private string? BlockOf(CharacterKey character)
    {
        if (!_bots.TryGet(character, out var bot) || !bot.IsConnected)
            return "BlockDisconnected";

        if (bot.State.IsFighting)
            return "BlockFighting";

        if (bot.IsPaused)
            return "BlockTakenOver";

        if (bot.IsActing || bot.Activity is { IsOver: false } || _going.ContainsKey(character))
            return "BlockBusy";

        return _marketplaces.Value.Values.All(maps => maps.Count is 0) ? "BlockNoMarketplace" : null;
    }

    // One stop a kind of marketplace that sells some of the items, the items of each in the order asked; and the items no
    // marketplace D3B saw open lists, or none the pack places, in the order asked.
    private (List<MarketStop> Stops, List<int> Unsold) StopsOf(IEnumerable<int> itemIds)
    {
        var kinds = new Dictionary<MarketplaceKind, (List<int> Items, Dictionary<int, int> Types)>();
        var unsold = new List<int>();

        try
        {
            foreach (var itemId in itemIds.Distinct())
            {
                if (Marketplaces.KindOf(_tables, itemId, out var type) is not { } kind || _marketplaces.Value[kind].Count is 0)
                {
                    unsold.Add(itemId);

                    continue;
                }

                if (!kinds.TryGetValue(kind, out var stop))
                    kinds[kind] = stop = ([], []);

                stop.Items.Add(itemId);
                stop.Types[itemId] = type;
            }
        }
        catch (Exception exception) when (exception is KeyNotFoundException or PackFormatException)
        {
            return ([], [.. itemIds.Distinct()]);
        }

        return ([.. kinds.Select(pair => new MarketStop(pair.Key, _marketplaces.Value[pair.Key], pair.Value.Types[pair.Value.Items[0]], pair.Value.Items, pair.Value.Types))], unsold);
    }

    // An item's history is wanted when none of it on the bot's server is younger than HistoryFreshFor.
    private Func<int, bool>? HistoryWish(BotContext context)
    {
        if (_histories is not { } histories)
            return null;

        var serverId = context.ServerId;

        return itemId => histories.Find(serverId, itemId) is not { } known || context.Time.GetUtcNow() - known.SeenAt >= HistoryFreshFor;
    }
}
