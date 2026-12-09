using System.Collections.Concurrent;
using D3B.Bot.Network;
using D3B.Network.Relay;
using D3B.Protocol.Game;
using D3B.Protocol.Translation;

namespace D3B.Bot.Market;

/// <summary>Records every item's price a marketplace lists through D3B, every equipment item's objects with their lines, and every sales history it gives, whoever asked it, the player or a bot (D617, D625, D630).</summary>
/// <remarks>
/// Each price and history goes to the server the game connection plays on (<see cref="GameAccount.ServerId"/>), 0 when its
/// selection was not seen, and a character chosen makes its server's prices the ones given. A marketplace's lots are those
/// it opened with; each size's cheapest price goes with the item's price (D622). A history is of the item last asked on the
/// connection, the client's request or D3B's: an item never sold has a history of no period, which names no item.
/// </remarks>
internal sealed class MarketObserver : IGameObserver
{
    private readonly ItemPrices _prices;
    private readonly ItemHistories _histories;
    private readonly ItemListings _listings;
    private readonly TimeProvider _time;
    private readonly ConcurrentDictionary<GameSession, IReadOnlyList<int>> _lots = new();
    private readonly ConcurrentDictionary<GameSession, int> _historyAsked = new();

    public MarketObserver(ItemPrices prices, ItemHistories histories, ItemListings listings, TimeProvider time)
    {
        _prices = prices;
        _histories = histories;
        _listings = listings;
        _time = time;
    }

    public void OnSessionStarted(GameSession session)
    {
        // Runs at once when the connection already closed.
        session.Closed.Register(() =>
        {
            _lots.TryRemove(session, out _);
            _historyAsked.TryRemove(session, out _);
        });
    }

    public void OnFrame(GameSession session, RelayDirection direction, DecodedGameFrame frame)
    {
        if (!frame.IsRead)
            return;

        if (direction is RelayDirection.FromClient)
        {
            OnRequest(session, frame);

            return;
        }

        var serverId = session.Account?.ServerId ?? 0;

        switch (frame.Content)
        {
            case CharacterSelectionEvent { Success: not null }:
                _prices.PlayOn(serverId);
                break;
            case MarketBuyerStartedEvent { Marketplace: { } descriptor }:
                _lots[session] = [.. descriptor.LotSizes];
                break;
            case MarketItemPricesEvent listed when MarketPrices.Cheapest(listed, _lots.GetValueOrDefault(session) ?? [], _time.GetUtcNow()) is { } price:
                _prices.Record(serverId, price, MarketPrices.Lots(listed, _lots.GetValueOrDefault(session) ?? []));

                // The same answer lists an equipment item's objects with their lines: no request more (D630).
                if (Marketplaces.KindOf(listed.Offers[0].ItemType) is MarketplaceKind.Equipment && MarketPrices.Listing(listed, _lots.GetValueOrDefault(session) ?? [], price.SeenAt) is { } listing)
                    _listings.Record(serverId, listing);

                break;
            case MarketItemHistoryEvent answer when _historyAsked.TryRemove(session, out var itemId):
                _histories.Record(serverId, MarketPrices.History(itemId, answer, _time.GetUtcNow()));
                break;
        }
    }

    public void OnSent(GameSession session, DecodedGameFrame frame)
    {
        if (frame.IsRead)
            OnRequest(session, frame);
    }

    private void OnRequest(GameSession session, DecodedGameFrame frame)
    {
        if (frame.Content is MarketItemHistoryRequest asked)
            _historyAsked[session] = asked.ItemId;
    }
}
