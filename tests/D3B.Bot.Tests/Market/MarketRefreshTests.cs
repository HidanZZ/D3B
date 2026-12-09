using D3B.Bot.Characters;
using D3B.Bot.Market;
using D3B.Bot.Network;
using D3B.Bot.Runtime;
using D3B.Bot.Tests.Runtime;
using D3B.Data.Tests;
using D3B.Protocol.Game;

namespace D3B.Bot.Tests.Market;

/// <summary>The marketplaces' prices recorded as the player browses one, and asked by the bot of the one a character has open (D617).</summary>
public sealed class MarketRefreshTests
{
    private static readonly GameAccount _account = TestPlay.Account with { ServerId = 401 };
    private static readonly TimeSpan _between = TimeSpan.FromSeconds(1);

    private static MarketBuyerStartedEvent Runes()
    {
        return new MarketBuyerStartedEvent { Marketplace = new MarketDescriptor { LotSizes = { 1, 10, 100, 1000 }, ItemTypes = { TestPlay.RuneType } } };
    }

    private static MarketItemPricesEvent Listed(int itemId, params long[] prices)
    {
        return new MarketItemPricesEvent { Number3 = itemId, Offers = { new MarketOffer { ItemId = itemId, Prices = { prices } } } };
    }

    private static async Task<TimeSpan> AdvanceUntilAsync(TestPlay play, Func<bool> condition)
    {
        var deadline = DateTime.UtcNow + Polling.Deadline;
        var advanced = TimeSpan.Zero;

        while (!condition())
        {
            Assert.True(DateTime.UtcNow < deadline, "The refresh never got there.");
            await Task.Delay(5, TestContext.Current.CancellationToken);
            play.Time.Advance(TimeSpan.FromMilliseconds(100));
            advanced += TimeSpan.FromMilliseconds(100);
        }

        return advanced;
    }

    [Fact]
    public async Task EveryPriceTheMarketplaceListsAsThePlayerBrowsesIsRecordedForTheServerPlayedOn()
    {
        var prices = new ItemPrices();
        await using var play = new TestPlay([new MarketObserver(prices, new ItemHistories(prices), new ItemListings(prices), TimeProvider.System)]);
        var (connection, bot) = await play.EnterAsync(300, TestPlay.MapId, _account);

        connection.Server(Runes());
        connection.Client(new MarketItemPricesRequest { ItemId = TestPlay.VitalityRuneId, Follow = true });
        connection.Server(Listed(TestPlay.VitalityRuneId, 150, 1_400, 13_000, 0));
        connection.Client(new MarketItemPricesRequest { ItemId = TestPlay.ActionRuneId, Follow = true });
        connection.Server(Listed(TestPlay.ActionRuneId));
        await bot.ProcessedAsync();

        Assert.Equal(401, prices.ServerId);
        Assert.Equal((130, 100), prices.Find(401, TestPlay.VitalityRuneId) is { } price ? (price.UnitPrice, price.LotSize) : default);
        Assert.Equal([TestPlay.VitalityRuneId], prices.All.Keys);
        Assert.False(bot.IsPaused);
    }

    [Fact]
    public async Task EveryHistoryTheMarketplaceGivesAsThePlayerBrowsesReplacesTheItemsOnTheServerPlayedOn()
    {
        var prices = new ItemPrices();
        var histories = new ItemHistories(prices);
        var changed = new List<int>();
        await using var play = new TestPlay([new MarketObserver(prices, histories, new ItemListings(prices), TimeProvider.System)]);
        var (connection, bot) = await play.EnterAsync(300, TestPlay.MapId, _account);

        prices.PlayOn(401);
        histories.Remember(401, new ItemHistory(TestPlay.VitalityRuneId, DateTimeOffset.UnixEpoch, [new MarketSale(DateTimeOffset.UnixEpoch, 1, 1)], []));
        histories.Changed += (_, itemId) => changed.Add(itemId);
        connection.Server(Runes());
        connection.Client(new MarketItemHistoryRequest { ItemId = TestPlay.VitalityRuneId });
        connection.Server(new MarketItemHistoryEvent
        {
            Hours =
            {
                new MarketSales { ItemId = TestPlay.VitalityRuneId, AveragePrice = 157, Time = "2026-11-29T21:26:18.866391232Z", Quantity = 1_420 },
                new MarketSales { ItemId = TestPlay.VitalityRuneId, AveragePrice = 166, Time = "2026-11-28T21:57:35.680005626Z", Quantity = 1_600 },
            },
            Days = { new MarketSales { ItemId = TestPlay.VitalityRuneId, AveragePrice = 164, Time = "2026-11-29T21:26:18.866391232Z", Quantity = 18_287 } },
        });

        // An item never sold: its history holds no period, which names no item.
        connection.Client(new MarketItemHistoryRequest { ItemId = TestPlay.ActionRuneId });
        connection.Server(new MarketItemHistoryEvent());
        await bot.ProcessedAsync();

        var vitality = histories.Of(TestPlay.VitalityRuneId);

        Assert.NotNull(vitality);
        Assert.Equal([1_600, 1_420], vitality.Hours.Select(sale => sale.Quantity));
        Assert.Equal((164L, 18_287), (vitality.Days.Single().AveragePrice, vitality.Days.Single().Quantity));
        Assert.Equal(new ItemHistory(TestPlay.ActionRuneId, histories.Find(401, TestPlay.ActionRuneId)!.SeenAt, [], []), histories.Find(401, TestPlay.ActionRuneId));
        Assert.Equal([TestPlay.VitalityRuneId, TestPlay.ActionRuneId], changed);
        Assert.False(bot.IsPaused);
    }

    [Fact]
    public async Task TheRefreshAsksOneItemAtATimeAndStopsAsTheMarketplaceCloses()
    {
        var prices = new ItemPrices();
        await using var play = new TestPlay([new MarketObserver(prices, new ItemHistories(prices), new ItemListings(prices), TimeProvider.System)]);
        var refresh = new MarketRefresh(play.Bots);
        var changes = 0;

        refresh.CanRefreshChanged += (_, _) => Interlocked.Increment(ref changes);
        // The price trips' fastest pace is not the refresh's: it waits the time between two steps (D629).
        play.Bots.Delays = BotDelays.Measured with { BetweenSteps = _between, MarketPace = MarketPace.Fastest };

        var (connection, bot) = await play.EnterAsync(300, TestPlay.MapId, _account);

        Assert.False(refresh.CanRefresh(TestPlay.Key));
        await Assert.ThrowsAsync<InvalidOperationException>(() => refresh.RefreshAsync(TestPlay.Key, [TestPlay.VitalityRuneId], TestContext.Current.CancellationToken));

        connection.Server(Runes());
        await bot.ProcessedAsync();
        await Polling.UntilAsync(() => Volatile.Read(ref changes) is 1);

        Assert.True(refresh.CanRefresh(TestPlay.Key));

        var refreshed = refresh.RefreshAsync(TestPlay.Key, [TestPlay.VitalityRuneId, TestPlay.ActionRuneId, TestPlay.VitalityRuneId, TestPlay.MovementRuneId], TestContext.Current.CancellationToken);

        Assert.Equal(new MarketItemPricesRequest { ItemId = TestPlay.VitalityRuneId, Follow = true }, await connection.SentAsync(1));
        await bot.ProcessedAsync();
        Assert.Single(connection.Sent);

        // Answered, the next item waits the time between two steps: never a burst. As the client does, the item shown is no
        // longer followed, then the next is.
        connection.Server(Listed(TestPlay.VitalityRuneId, 150, 1_400, 13_000, 0));

        Assert.True(await AdvanceUntilAsync(play, () => connection.Sent.Count is 3) >= _between);
        Assert.Equal(new MarketItemPricesRequest { ItemId = TestPlay.VitalityRuneId }, connection.Sent[1]);
        Assert.Equal(new MarketItemPricesRequest { ItemId = TestPlay.ActionRuneId, Follow = true }, connection.Sent[2]);

        // The player closes the marketplace: the refresh stops with what it recorded, the bot not taken over.
        connection.Client(new DialogLeaveRequest());
        connection.Server(new ExchangeLeaveEvent());
        await AdvanceUntilAsync(play, () => refreshed.IsCompleted);

        Assert.Equal(1, await refreshed);
        Assert.Equal(3, connection.Sent.Count);
        Assert.Equal((130, 100), prices.Find(401, TestPlay.VitalityRuneId) is { } price ? (price.UnitPrice, price.LotSize) : default);
        Assert.False(bot.IsPaused);
        Assert.False(refresh.CanRefresh(TestPlay.Key));
        await Polling.UntilAsync(() => Volatile.Read(ref changes) is 2);
    }

    [Fact]
    public async Task AnItemTheMarketplaceLeavesUnansweredIsPassedOnceTheAnswerDelayIsOver()
    {
        await using var play = new TestPlay();
        var refresh = new MarketRefresh(play.Bots);
        var (connection, bot) = await play.EnterAsync(300, TestPlay.MapId, _account);

        connection.Server(Runes());
        await bot.ProcessedAsync();

        var refreshed = refresh.RefreshAsync(TestPlay.Key, [TestPlay.AmuletId, TestPlay.ChanceRuneId], TestContext.Current.CancellationToken);

        await connection.SentAsync(1);

        Assert.True(await AdvanceUntilAsync(play, () => connection.Sent.Count is 3) >= BotDelays.Measured.Answer);

        connection.Server(Listed(TestPlay.ChanceRuneId, 0, 900));

        Assert.Equal(1, await refreshed);
        Assert.Equal(new MarketItemPricesRequest { ItemId = TestPlay.ChanceRuneId }, connection.Sent[^1]);
        Assert.Equal(4, connection.Sent.Count);
    }

    [Fact]
    public async Task AMarketplaceOpenToSellIsNotAsked()
    {
        await using var play = new TestPlay();
        var refresh = new MarketRefresh(play.Bots);
        var (connection, bot) = await play.EnterAsync(300, TestPlay.MapId, _account);

        connection.Server(new MarketSellerStartedEvent { Marketplace = Runes().Marketplace });
        await bot.ProcessedAsync();

        Assert.True(bot.State.IsInDialog);
        Assert.False(refresh.CanRefresh(TestPlay.Key));
        Assert.False(refresh.CanRefresh(new CharacterKey(TestPlay.AccountId, 1)));
    }
}
