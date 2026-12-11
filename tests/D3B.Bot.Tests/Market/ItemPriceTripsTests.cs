using System.Globalization;
using D3B.Bot.Market;
using D3B.Bot.Network;
using D3B.Bot.Runtime;
using D3B.Bot.Tests.Movement;
using D3B.Bot.Tests.Runtime;
using D3B.Bot.Tests.Smithmagic;
using D3B.Protocol.Game;
using Google.Protobuf;

namespace D3B.Bot.Tests.Market;

/// <summary>The prices of any items read on one trip through the nearest marketplace of each kind they need, and back once (D624).</summary>
public sealed class ItemPriceTripsTests
{
    private const int ResourceTypeId = 38;
    private const int BreadTypeId = 33;
    private const int ConsumablesInstanceId = 1_014;

    private static readonly GameAccount _account = TestPlay.Account with { ServerId = 401 };

    // The east map as a marketplace's: its bush the runes' marketplace, its stall the resources'.
    private static MapInformationEvent Marketplaces(int cell)
    {
        var information = TestRuneTrip.Marketplace(cell);

        information.InteractiveElements.Add(new InteractiveElement
        {
            ElementId = TestPlay.StallElementId,
            InteractiveId = 313,
            OnCurrentMap = true,
            EnabledSkills = { new InteractiveSkill { SkillId = 355, InstanceId = TestPlay.StallInstanceId } },
        });

        return information;
    }

    // The inside behind the first map's door, its chest listed as the consumables' marketplace.
    private static MapInformationEvent Inside(int cell)
    {
        var information = TestPlay.Information(cell, TestPlay.InsideMapId);

        information.InteractiveElements.Add(new InteractiveElement
        {
            ElementId = TestPlay.ChestElementId,
            InteractiveId = 315,
            OnCurrentMap = true,
            EnabledSkills = { new InteractiveSkill { SkillId = 355, InstanceId = ConsumablesInstanceId } },
        });

        return information;
    }

    private static MarketItemPricesEvent Listed(int itemId, int typeId, params long[] prices)
    {
        return new MarketItemPricesEvent { ItemId = itemId, ItemType = typeId, Offers = { new MarketOffer { ItemId = itemId, Prices = { prices }, Uid = 1 } } };
    }

    [Fact]
    public async Task ARunesAndAResourcesMarketplaceAreVisitedOnOneTripThatComesBackOnce()
    {
        CultureInfo.CurrentUICulture = CultureInfo.InvariantCulture;

        var prices = new ItemPrices();
        await using var play = new TestPlay([new MarketObserver(prices, new ItemHistories(prices), new ItemListings(prices), TimeProvider.System)]);
        var trips = new ItemPriceTrips(play.Bots, play.Tables);
        var (connection, bot) = await play.EnterAsync(TestPlay.TreeCell + 14, TestPlay.MapId, _account);
        var read = 0;

        async Task<IMessage> NextAsync()
        {
            while (true)
            {
                var request = await TestWalks.SentAsync(play, connection, ++read);

                if (request is not MapMovementRequest)
                    return request;

                await TestWalks.WalkedAsync(play, connection, read);
            }
        }

        Assert.True(trips.CanFetch(TestPlay.Key, out var whyNot));
        Assert.Null(whyNot);

        var going = trips.FetchAsync(TestPlay.Key, [TestPlay.VitalityRuneId, TestPlay.Ash, TestPlay.ChanceRuneId], ItemFetchMode.Prices, TestContext.Current.CancellationToken);

        // Both marketplaces are on the east map: one journey there.
        Assert.Equal(TestPlay.ActionCell, await TestWalks.WalkedAsync(play, connection, ++read, new MapCurrentEvent { MapId = TestPlay.EastMapId }));
        connection.Server(Marketplaces(253));
        Assert.False(trips.CanFetch(TestPlay.Key, out whyNot));
        Assert.Equal("The character is busy: it runs an activity or another trip.", whyNot);

        // The runes' first, as the first item asked is a rune: both runes read there, one at a time.
        var runes = Assert.IsType<InteractiveUseRequest>(await NextAsync());

        Assert.Equal((TestPlay.BushElementId, TestPlay.MarketplaceInstanceId), (runes.ElementId, runes.SkillInstanceId));
        connection.Server(new InteractiveUsedEvent { ElementId = TestPlay.BushElementId, ActorId = TestPlay.CharacterId, SkillId = 355 });
        connection.Server(new MarketBuyerStartedEvent { Marketplace = new MarketDescriptor { LotSizes = { 1, 10, 100, 1000 }, ItemTypes = { TestPlay.RuneType } } });
        Assert.Equal(new MarketItemPricesRequest { ItemId = TestPlay.VitalityRuneId, Follow = true }, await NextAsync());
        connection.Server(Listed(TestPlay.VitalityRuneId, TestPlay.RuneType, 150, 1_400, 0, 0));
        Assert.Equal(new MarketItemPricesRequest { ItemId = TestPlay.VitalityRuneId }, await NextAsync());
        Assert.Equal(new MarketItemPricesRequest { ItemId = TestPlay.ChanceRuneId, Follow = true }, await NextAsync());
        connection.Server(Listed(TestPlay.ChanceRuneId, TestPlay.RuneType, 90, 0, 0, 0));
        Assert.Equal(new MarketItemPricesRequest { ItemId = TestPlay.ChanceRuneId }, await NextAsync());
        Assert.Equal(new DialogLeaveRequest(), await NextAsync());
        connection.Server(new ExchangeLeaveEvent());

        // Then the resources', on the same map: no journey between them.
        var resources = Assert.IsType<InteractiveUseRequest>(await NextAsync());

        Assert.Equal((TestPlay.StallElementId, TestPlay.StallInstanceId), (resources.ElementId, resources.SkillInstanceId));
        connection.Server(new InteractiveUsedEvent { ElementId = TestPlay.StallElementId, ActorId = TestPlay.CharacterId, SkillId = 355 });
        connection.Server(new MarketBuyerStartedEvent { Marketplace = new MarketDescriptor { LotSizes = { 1, 10, 100, 1000 }, ItemTypes = { ResourceTypeId } } });
        Assert.Equal(new MarketItemPricesRequest { ItemId = TestPlay.Ash, Follow = true }, await NextAsync());
        connection.Server(Listed(TestPlay.Ash, ResourceTypeId, 12, 100, 900, 0));
        Assert.Equal(new MarketItemPricesRequest { ItemId = TestPlay.Ash }, await NextAsync());
        Assert.Equal(new DialogLeaveRequest(), await NextAsync());
        connection.Server(new ExchangeLeaveEvent());

        // One way back.
        Assert.Equal(new MapChangeRequest { MapId = (int)TestPlay.MapId }, await NextAsync());
        connection.Server(new MapCurrentEvent { MapId = TestPlay.MapId });
        connection.Client(new MapInformationRequest { MapId = (int)TestPlay.MapId });
        connection.Server(TestPlay.Information(279));

        var fetched = await TestWalks.AdvanceUntilDoneAsync(play.Time, going);

        Assert.Equal((3, 0, 0), (fetched.Recorded, fetched.Skipped.Count, fetched.Unsold.Count));
        Assert.Equal(TestPlay.MapId, bot.State.MapId);
        Assert.Single(connection.Sent, request => request is MapChangeRequest);
        Assert.Equal(2, connection.Sent.Count(request => request is InteractiveUseRequest));
        Assert.Equal((140L, 90L, 9L), (prices.Find(401, TestPlay.VitalityRuneId)?.UnitPrice ?? 0, prices.Find(401, TestPlay.ChanceRuneId)?.UnitPrice ?? 0, prices.Find(401, TestPlay.Ash)?.UnitPrice ?? 0));
        Assert.Equal([new LotPrice(1, 12), new LotPrice(10, 100), new LotPrice(100, 900)], prices.FindLots(401, TestPlay.Ash));
        Assert.True(trips.CanFetch(TestPlay.Key, out _));
    }

    [Fact]
    public async Task ADisconnectedCharacterIsRefusedSayingWhy()
    {
        CultureInfo.CurrentUICulture = CultureInfo.InvariantCulture;

        await using var play = new TestPlay();
        var trips = new ItemPriceTrips(play.Bots, play.Tables);

        Assert.False(trips.CanFetch(TestPlay.Key, out var whyNot));
        Assert.Equal("The character is not connected.", whyNot);

        var refused = await Assert.ThrowsAsync<InvalidOperationException>(() => trips.FetchAsync(TestPlay.Key, [TestPlay.VitalityRuneId], ItemFetchMode.Prices, TestContext.Current.CancellationToken));

        Assert.Equal("The character is not connected.", refused.Message);
    }

    [Fact]
    public async Task ItemsNoKnownMarketplaceSellsAreRefusedWithoutLeaving()
    {
        CultureInfo.CurrentUICulture = CultureInfo.InvariantCulture;

        await using var play = new TestPlay();
        var trips = new ItemPriceTrips(play.Bots, play.Tables);
        var (connection, _) = await play.EnterAsync(TestPlay.TreeCell + 14);

        var refused = await Assert.ThrowsAsync<InvalidOperationException>(() => trips.FetchAsync(TestPlay.Key, [TestPlay.QuestObject, TestPlay.CosmeticShield, 999_999], ItemFetchMode.Histories, TestContext.Current.CancellationToken));

        Assert.Equal("No marketplace D3B knows sells these items.", refused.Message);
        Assert.Empty(connection.Sent);
    }

    [Fact]
    public async Task AnItemOfATypeNoMarketplaceOpenedListsIsLeftOutBeforeLeavingAndSaid()
    {
        CultureInfo.CurrentUICulture = CultureInfo.InvariantCulture;

        // The cosmetics' hint on the map north would have drawn the trip there for the shield, as a guess of its kind did in Astrub.
        await using var play = new TestPlay();
        var trips = new ItemPriceTrips(play.Bots, play.Tables);
        var (connection, bot) = await play.EnterAsync(TestPlay.TreeCell + 14);
        var server = new Server(play, connection, mapId => mapId is TestPlay.EastMapId ? Marketplaces(253) : TestPlay.Information(300, mapId));
        var going = trips.FetchAsync(TestPlay.Key, [TestPlay.CosmeticShield, TestPlay.Ash], ItemFetchMode.Prices, TestContext.Current.CancellationToken);

        Assert.Equal(TestPlay.StallElementId, Assert.IsType<InteractiveUseRequest>(await server.NextAsync()).ElementId);
        connection.Server(new InteractiveUsedEvent { ElementId = TestPlay.StallElementId, ActorId = TestPlay.CharacterId, SkillId = 355 });
        connection.Server(new MarketBuyerStartedEvent { Marketplace = new MarketDescriptor { LotSizes = { 1, 10, 100, 1000 }, ItemTypes = { ResourceTypeId } } });
        Assert.Equal(new MarketItemPricesRequest { ItemId = TestPlay.Ash, Follow = true }, await server.NextAsync());
        connection.Server(Listed(TestPlay.Ash, ResourceTypeId, 12, 100, 900, 0));
        Assert.Equal(new MarketItemPricesRequest { ItemId = TestPlay.Ash }, await server.NextAsync());
        Assert.Equal(new DialogLeaveRequest(), await server.NextAsync());
        connection.Server(new ExchangeLeaveEvent());

        var fetched = await server.UntilDoneAsync(going);

        Assert.Equal((1, 0), (fetched.Recorded, fetched.Skipped.Count));
        Assert.Equal([TestPlay.CosmeticShield], fetched.Unsold);
        Assert.Equal(["Items no marketplace D3B has seen open sells were left out: 1."], fetched.Notes);
        Assert.Equal([TestPlay.EastMapId, TestPlay.MapId], server.Entered);
        Assert.Equal(TestPlay.MapId, bot.State.MapId);
    }

    [Fact]
    public async Task EachItemsHistoryIsAskedRightAfterItsPriceUnlessAFreshOneIsKnownOnTheBotsServer()
    {
        CultureInfo.CurrentUICulture = CultureInfo.InvariantCulture;

        var prices = new ItemPrices();
        var histories = new ItemHistories(prices);
        await using var play = new TestPlay([new MarketObserver(prices, histories, new ItemListings(prices), TimeProvider.System)]);
        var trips = new ItemPriceTrips(play.Bots, play.Tables, histories);
        var (connection, _) = await play.EnterAsync(TestPlay.TreeCell + 14, TestPlay.MapId, _account);
        var server = new Server(play, connection, mapId => mapId is TestPlay.EastMapId ? Marketplaces(253) : TestPlay.Information(300, mapId));
        var now = play.Time.GetUtcNow();

        // The chestnut's history on the bot's server is 5 hours old, fresh; on another server it would not count.
        histories.Remember(401, new ItemHistory(TestPlay.Chestnut, now.AddHours(-5), [], []));
        histories.Remember(402, new ItemHistory(TestPlay.Ash, now.AddMinutes(-5), [], []));

        var going = trips.FetchAsync(TestPlay.Key, [TestPlay.Ash, TestPlay.Chestnut], ItemFetchMode.Prices, TestContext.Current.CancellationToken);

        Assert.Equal(TestPlay.StallElementId, Assert.IsType<InteractiveUseRequest>(await server.NextAsync()).ElementId);
        connection.Server(new InteractiveUsedEvent { ElementId = TestPlay.StallElementId, ActorId = TestPlay.CharacterId, SkillId = 355 });
        connection.Server(new MarketBuyerStartedEvent { Marketplace = new MarketDescriptor { LotSizes = { 1, 10, 100, 1000 }, ItemTypes = { ResourceTypeId } } });
        Assert.Equal(new MarketItemPricesRequest { ItemId = TestPlay.Ash, Follow = true }, await server.NextAsync());
        connection.Server(Listed(TestPlay.Ash, ResourceTypeId, 12, 100, 900, 0));

        // The ash still followed, as the player's client asks it.
        Assert.Equal(new MarketItemHistoryRequest { ItemId = TestPlay.Ash }, await server.NextAsync());
        connection.Server(new MarketItemHistoryEvent
        {
            Hours = { new MarketSales { ItemId = TestPlay.Ash, AveragePrice = 11, Time = "2026-11-29T20:44:43.070871912Z", Quantity = 610 } },
            Days = { new MarketSales { ItemId = TestPlay.Ash, AveragePrice = 12, Time = "2026-11-29T21:26:18.866391232Z", Quantity = 18_287 } },
        });
        Assert.Equal(new MarketItemPricesRequest { ItemId = TestPlay.Ash }, await server.NextAsync());
        Assert.Equal(new MarketItemPricesRequest { ItemId = TestPlay.Chestnut, Follow = true }, await server.NextAsync());
        connection.Server(Listed(TestPlay.Chestnut, ResourceTypeId, 30, 0, 0, 0));
        Assert.Equal(new MarketItemPricesRequest { ItemId = TestPlay.Chestnut }, await server.NextAsync());
        Assert.Equal(new DialogLeaveRequest(), await server.NextAsync());
        connection.Server(new ExchangeLeaveEvent());

        var fetched = await server.UntilDoneAsync(going);
        var ash = histories.Find(401, TestPlay.Ash);

        Assert.Equal((2, 1), (fetched.Recorded, fetched.Histories));
        Assert.Single(connection.Sent, request => request is MarketItemHistoryRequest);
        Assert.NotNull(ash);
        Assert.Equal([(new DateTimeOffset(2026, 11, 29, 20, 44, 43, TimeSpan.Zero).AddTicks(708_719), 11L, 610)], ash.Hours.Select(sale => (sale.Time, sale.AveragePrice, sale.Quantity)));
        Assert.Equal(18_287, ash.Days.Single().Quantity);
    }

    [Theory]
    [InlineData(ItemFetchMode.PricesForced)]
    [InlineData(ItemFetchMode.Histories)]
    public async Task AForcedOrHistoryOnlyTripAsksEveryHistoryHoweverFreshEachItemFollowedOnce(ItemFetchMode mode)
    {
        CultureInfo.CurrentUICulture = CultureInfo.InvariantCulture;

        var prices = new ItemPrices();
        var histories = new ItemHistories(prices);
        await using var play = new TestPlay([new MarketObserver(prices, histories, new ItemListings(prices), TimeProvider.System)]);
        var trips = new ItemPriceTrips(play.Bots, play.Tables, histories);
        var (connection, _) = await play.EnterAsync(TestPlay.TreeCell + 14, TestPlay.MapId, _account);
        var server = new Server(play, connection, mapId => mapId is TestPlay.EastMapId ? Marketplaces(253) : TestPlay.Information(300, mapId));
        var now = play.Time.GetUtcNow();

        // Both histories are minutes old on the bot's server: a trip for prices would ask neither.
        histories.Remember(401, new ItemHistory(TestPlay.Ash, now.AddMinutes(-5), [], []));
        histories.Remember(401, new ItemHistory(TestPlay.Chestnut, now.AddMinutes(-5), [], []));

        var going = trips.FetchAsync(TestPlay.Key, [TestPlay.Ash, TestPlay.Chestnut], mode, TestContext.Current.CancellationToken);

        Assert.Equal(TestPlay.StallElementId, Assert.IsType<InteractiveUseRequest>(await server.NextAsync()).ElementId);
        connection.Server(new InteractiveUsedEvent { ElementId = TestPlay.StallElementId, ActorId = TestPlay.CharacterId, SkillId = 355 });
        connection.Server(new MarketBuyerStartedEvent { Marketplace = new MarketDescriptor { LotSizes = { 1, 10, 100, 1000 }, ItemTypes = { ResourceTypeId } } });

        foreach (var (item, price) in new[] { (TestPlay.Ash, 12L), (TestPlay.Chestnut, 30L) })
        {
            Assert.Equal(new MarketItemPricesRequest { ItemId = item, Follow = true }, await server.NextAsync());
            connection.Server(Listed(item, ResourceTypeId, price, 0, 0, 0));
            Assert.Equal(new MarketItemHistoryRequest { ItemId = item }, await server.NextAsync());
            connection.Server(new MarketItemHistoryEvent { Days = { new MarketSales { ItemId = item, AveragePrice = price, Time = "2026-11-29T21:26:18.866391232Z", Quantity = 100 } } });
            Assert.Equal(new MarketItemPricesRequest { ItemId = item }, await server.NextAsync());
        }

        Assert.Equal(new DialogLeaveRequest(), await server.NextAsync());
        connection.Server(new ExchangeLeaveEvent());

        var fetched = await server.UntilDoneAsync(going);

        // The price that came with following each item is recorded; no other price was asked.
        Assert.Equal((2, 2), (fetched.Recorded, fetched.Histories));
        Assert.Equal(4, connection.Sent.Count(request => request is MarketItemPricesRequest));
        Assert.Equal((12L, 30L), (prices.Find(401, TestPlay.Ash)?.UnitPrice ?? 0, prices.Find(401, TestPlay.Chestnut)?.UnitPrice ?? 0));
        Assert.Equal(100, histories.Find(401, TestPlay.Chestnut)?.Days.Single().Quantity);
    }

    [Fact]
    public async Task AHintsMapWithoutItsMarketplaceIsSkippedSayingWhyAndTheTripGoesOnThenComesBack()
    {
        CultureInfo.CurrentUICulture = CultureInfo.InvariantCulture;

        // The equipment's hint stands on the map north, which no door leaves and whose information names no marketplace.
        await using var play = new TestPlay();
        var trips = new ItemPriceTrips(play.Bots, play.Tables);
        var (connection, bot) = await play.EnterAsync(TestPlay.TreeCell + 14);
        var server = new Server(play, connection, mapId => mapId is TestPlay.EastMapId ? Marketplaces(253) : TestPlay.Information(300, mapId));
        var going = trips.FetchAsync(TestPlay.Key, [TestPlay.AmuletId, TestPlay.Ash], ItemFetchMode.Prices, TestContext.Current.CancellationToken);

        Assert.Equal(TestPlay.StallElementId, Assert.IsType<InteractiveUseRequest>(await server.NextAsync()).ElementId);
        connection.Server(new InteractiveUsedEvent { ElementId = TestPlay.StallElementId, ActorId = TestPlay.CharacterId, SkillId = 355 });
        connection.Server(new MarketBuyerStartedEvent { Marketplace = new MarketDescriptor { LotSizes = { 1, 10, 100, 1000 }, ItemTypes = { ResourceTypeId } } });
        Assert.Equal(new MarketItemPricesRequest { ItemId = TestPlay.Ash, Follow = true }, await server.NextAsync());
        connection.Server(Listed(TestPlay.Ash, ResourceTypeId, 12, 100, 900, 0));
        Assert.Equal(new MarketItemPricesRequest { ItemId = TestPlay.Ash }, await server.NextAsync());
        Assert.Equal(new DialogLeaveRequest(), await server.NextAsync());
        connection.Server(new ExchangeLeaveEvent());

        var fetched = await server.UntilDoneAsync(going);

        Assert.Equal(1, fetched.Recorded);
        Assert.Equal([new MarketStopSkip(MarketplaceKind.Equipment, MarketStopEnd.NotFound, 1)], fetched.Skipped);
        Assert.Equal(["The equipment's marketplace was skipped, unread prices: 1. It is neither on its hint's map nor one door away."], fetched.Notes);
        Assert.Contains(TestPlay.NorthMapId, server.Entered);
        Assert.Equal(TestPlay.MapId, server.Entered[^1]);
        Assert.Equal(TestPlay.MapId, bot.State.MapId);
        Assert.Single(connection.Sent, request => request is InteractiveUseRequest);
    }

    [Fact]
    public async Task AMarketplaceOneDoorAwayFromItsHintIsFoundAndItsPricesRead()
    {
        CultureInfo.CurrentUICulture = CultureInfo.InvariantCulture;

        // The consumables' hint stands on the first map, in front of the door; the marketplace is in the inside, as Astrub's cosmetics' is.
        var prices = new ItemPrices();
        await using var play = TestPlay.WithAnInsideLeft([new MarketObserver(prices, new ItemHistories(prices), new ItemListings(prices), TimeProvider.System)]);
        var trips = new ItemPriceTrips(play.Bots, play.Tables);
        var (connection, bot) = await play.EnterAsync(TestPlay.TreeCell + 14, TestPlay.MapId, _account);
        var server = new Server(play, connection, mapId => mapId is TestPlay.InsideMapId ? Inside(396) : TestPlay.Information(TestPlay.TreeCell + 14, mapId));
        var going = trips.FetchAsync(TestPlay.Key, [TestPlay.Bread], ItemFetchMode.Prices, TestContext.Current.CancellationToken);

        Assert.Equal(new InteractiveUseRequest { ElementId = TestPlay.ChestElementId, SkillInstanceId = ConsumablesInstanceId }, await server.NextAsync());
        Assert.Equal([TestPlay.InsideMapId], server.Entered);
        connection.Server(new InteractiveUsedEvent { ElementId = TestPlay.ChestElementId, ActorId = TestPlay.CharacterId, SkillId = 355 });
        connection.Server(new MarketBuyerStartedEvent { Marketplace = new MarketDescriptor { LotSizes = { 1, 10, 100, 1000 }, ItemTypes = { BreadTypeId } } });
        Assert.Equal(new MarketItemPricesRequest { ItemId = TestPlay.Bread, Follow = true }, await server.NextAsync());
        connection.Server(Listed(TestPlay.Bread, BreadTypeId, 30, 250, 0, 0));
        Assert.Equal(new MarketItemPricesRequest { ItemId = TestPlay.Bread }, await server.NextAsync());
        Assert.Equal(new DialogLeaveRequest(), await server.NextAsync());
        connection.Server(new ExchangeLeaveEvent());

        var fetched = await server.UntilDoneAsync(going);

        Assert.Equal((1, 0, 0), (fetched.Recorded, fetched.Skipped.Count, fetched.Unsold.Count));
        Assert.Equal(25L, prices.Find(401, TestPlay.Bread)?.UnitPrice);
        Assert.Equal([TestPlay.InsideMapId, TestPlay.MapId], server.Entered);
        Assert.Equal(TestPlay.MapId, bot.State.MapId);
    }

    [Fact]
    public async Task AMarketplaceThatNeverOpensIsSkippedAndTheNextReadBeforeComingBack()
    {
        CultureInfo.CurrentUICulture = CultureInfo.InvariantCulture;

        await using var play = new TestPlay();
        var trips = new ItemPriceTrips(play.Bots, play.Tables);
        var (connection, bot) = await play.EnterAsync(TestPlay.TreeCell + 14);
        var server = new Server(play, connection, mapId => mapId is TestPlay.EastMapId ? Marketplaces(253) : TestPlay.Information(300, mapId));
        var going = trips.FetchAsync(TestPlay.Key, [TestPlay.Ash, TestPlay.VitalityRuneId], ItemFetchMode.Prices, TestContext.Current.CancellationToken);

        // The resources' stall is used, then nothing opens: the bot's answer delay passes.
        Assert.Equal(TestPlay.StallElementId, Assert.IsType<InteractiveUseRequest>(await server.NextAsync()).ElementId);
        connection.Server(new InteractiveUsedEvent { ElementId = TestPlay.StallElementId, ActorId = TestPlay.CharacterId, SkillId = 355 });

        Assert.Equal(TestPlay.BushElementId, Assert.IsType<InteractiveUseRequest>(await server.NextAsync()).ElementId);
        connection.Server(new InteractiveUsedEvent { ElementId = TestPlay.BushElementId, ActorId = TestPlay.CharacterId, SkillId = 355 });
        connection.Server(new MarketBuyerStartedEvent { Marketplace = new MarketDescriptor { LotSizes = { 1, 10, 100, 1000 }, ItemTypes = { TestPlay.RuneType } } });
        Assert.Equal(new MarketItemPricesRequest { ItemId = TestPlay.VitalityRuneId, Follow = true }, await server.NextAsync());
        connection.Server(Listed(TestPlay.VitalityRuneId, TestPlay.RuneType, 150, 1_400, 0, 0));
        Assert.Equal(new MarketItemPricesRequest { ItemId = TestPlay.VitalityRuneId }, await server.NextAsync());
        Assert.Equal(new DialogLeaveRequest(), await server.NextAsync());
        connection.Server(new ExchangeLeaveEvent());

        var fetched = await server.UntilDoneAsync(going);

        Assert.Equal(1, fetched.Recorded);
        Assert.Equal([new MarketStopSkip(MarketplaceKind.Resources, MarketStopEnd.NotOpened, 1)], fetched.Skipped);
        Assert.Equal(TestPlay.MapId, bot.State.MapId);
        Assert.Equal([TestPlay.EastMapId, TestPlay.MapId], server.Entered);
    }

    [Fact]
    public async Task APriceOrAHistoryTheMarketplaceNeverGivesIsPassedOnceTheDelayIsOverAndTheTripGoesOnThenComesBack()
    {
        CultureInfo.CurrentUICulture = CultureInfo.InvariantCulture;

        var prices = new ItemPrices();
        var histories = new ItemHistories(prices);
        await using var play = new TestPlay([new MarketObserver(prices, histories, new ItemListings(prices), TimeProvider.System)]);
        var trips = new ItemPriceTrips(play.Bots, play.Tables, histories);
        var (connection, bot) = await play.EnterAsync(TestPlay.TreeCell + 14, TestPlay.MapId, _account);
        var server = new Server(play, connection, mapId => mapId is TestPlay.EastMapId ? Marketplaces(253) : TestPlay.Information(300, mapId));
        var going = trips.FetchAsync(TestPlay.Key, [TestPlay.Ash, TestPlay.Chestnut, TestPlay.VitalityRuneId], ItemFetchMode.PricesForced, TestContext.Current.CancellationToken);

        // The resources' marketplace never answers the ash's price, then answers the chestnut's but never its history.
        Assert.Equal(TestPlay.StallElementId, Assert.IsType<InteractiveUseRequest>(await server.NextAsync()).ElementId);
        connection.Server(new InteractiveUsedEvent { ElementId = TestPlay.StallElementId, ActorId = TestPlay.CharacterId, SkillId = 355 });
        connection.Server(new MarketBuyerStartedEvent { Marketplace = new MarketDescriptor { LotSizes = { 1, 10, 100, 1000 }, ItemTypes = { ResourceTypeId } } });
        Assert.Equal(new MarketItemPricesRequest { ItemId = TestPlay.Ash, Follow = true }, await server.NextAsync());
        Assert.Equal(new MarketItemPricesRequest { ItemId = TestPlay.Ash }, await server.NextAsync());
        Assert.Equal(new MarketItemPricesRequest { ItemId = TestPlay.Chestnut, Follow = true }, await server.NextAsync());
        connection.Server(Listed(TestPlay.Chestnut, ResourceTypeId, 30, 0, 0, 0));
        Assert.Equal(new MarketItemHistoryRequest { ItemId = TestPlay.Chestnut }, await server.NextAsync());
        Assert.Equal(new MarketItemPricesRequest { ItemId = TestPlay.Chestnut }, await server.NextAsync());
        Assert.Equal(new DialogLeaveRequest(), await server.NextAsync());
        connection.Server(new ExchangeLeaveEvent());

        // The runes' marketplace, next, answers both.
        Assert.Equal(TestPlay.BushElementId, Assert.IsType<InteractiveUseRequest>(await server.NextAsync()).ElementId);
        connection.Server(new InteractiveUsedEvent { ElementId = TestPlay.BushElementId, ActorId = TestPlay.CharacterId, SkillId = 355 });
        connection.Server(new MarketBuyerStartedEvent { Marketplace = new MarketDescriptor { LotSizes = { 1, 10, 100, 1000 }, ItemTypes = { TestPlay.RuneType } } });
        Assert.Equal(new MarketItemPricesRequest { ItemId = TestPlay.VitalityRuneId, Follow = true }, await server.NextAsync());
        connection.Server(Listed(TestPlay.VitalityRuneId, TestPlay.RuneType, 150, 1_400, 0, 0));
        Assert.Equal(new MarketItemHistoryRequest { ItemId = TestPlay.VitalityRuneId }, await server.NextAsync());
        connection.Server(new MarketItemHistoryEvent { Days = { new MarketSales { ItemId = TestPlay.VitalityRuneId, AveragePrice = 150, Time = "2026-11-29T21:26:18.866391232Z", Quantity = 40 } } });
        Assert.Equal(new MarketItemPricesRequest { ItemId = TestPlay.VitalityRuneId }, await server.NextAsync());
        Assert.Equal(new DialogLeaveRequest(), await server.NextAsync());
        connection.Server(new ExchangeLeaveEvent());

        var fetched = await server.UntilDoneAsync(going);

        Assert.Equal((2, 1, 0), (fetched.Recorded, fetched.Histories, fetched.Skipped.Count));
        Assert.Null(prices.Find(401, TestPlay.Ash));
        Assert.Equal(TestPlay.MapId, bot.State.MapId);
        Assert.True(trips.CanFetch(TestPlay.Key, out _));
    }

    [Theory]
    [InlineData(MarketPace.Normal, 672)]
    [InlineData(MarketPace.Fast, 312)]
    [InlineData(MarketPace.Fastest, 216)]
    public async Task SixHundredItemsTakeAboutElevenMinutesAtTheNormalPaceFiveFastAndFourFastest(MarketPace pace, int seconds)
    {
        await using var play = new TestPlay();
        var trips = new ItemPriceTrips(play.Bots, play.Tables);

        // Each item's price and history, each answered in 60 ms, then 500, 200 or 120 ms.
        play.Bots.Delays = BotDelays.Measured with { MarketPace = pace };

        Assert.Equal(TimeSpan.FromSeconds(seconds), trips.DurationOf(600));
    }

    [Theory]
    [InlineData(MarketPace.Normal, 1_000)]
    [InlineData(MarketPace.Fast, 400)]
    [InlineData(MarketPace.Fastest, 200)]
    public async Task ATripWaitsBetweenItsRequestsAtThePaceTheBotsHadAsItLeft(MarketPace pace, int between)
    {
        var prices = new ItemPrices();
        var histories = new ItemHistories(prices);
        await using var play = new TestPlay([new MarketObserver(prices, histories, new ItemListings(prices), TimeProvider.System)]);
        var trips = new ItemPriceTrips(play.Bots, play.Tables, histories);
        var (connection, bot) = await play.EnterAsync(TestPlay.TreeCell + 14, TestPlay.MapId, _account);
        var server = new Server(play, connection, mapId => mapId is TestPlay.EastMapId ? Marketplaces(253) : TestPlay.Information(300, mapId));

        play.Bots.Delays = BotDelays.Measured with { BetweenSteps = TimeSpan.FromSeconds(1), MarketPace = pace };

        var going = trips.FetchAsync(TestPlay.Key, [TestPlay.Ash], ItemFetchMode.PricesForced, TestContext.Current.CancellationToken);

        Assert.Equal(TestPlay.StallElementId, Assert.IsType<InteractiveUseRequest>(await server.NextAsync()).ElementId);
        connection.Server(new InteractiveUsedEvent { ElementId = TestPlay.StallElementId, ActorId = TestPlay.CharacterId, SkillId = 355 });
        connection.Server(new MarketBuyerStartedEvent { Marketplace = new MarketDescriptor { LotSizes = { 1, 10, 100, 1000 }, ItemTypes = { ResourceTypeId } } });
        Assert.Equal(new MarketItemPricesRequest { ItemId = TestPlay.Ash, Follow = true }, await server.NextAsync());

        // A pace chosen once the trip left is the next trip's.
        play.Bots.Delays = BotDelays.Measured with { BetweenSteps = TimeSpan.FromSeconds(1), MarketPace = pace is MarketPace.Fastest ? MarketPace.Normal : MarketPace.Fastest };
        connection.Server(Listed(TestPlay.Ash, ResourceTypeId, 12, 0, 0, 0));

        var answered = play.Time.GetUtcNow();

        // One request at a time: the history is asked once the price was answered and the pace's wait passed.
        Assert.Equal(new MarketItemHistoryRequest { ItemId = TestPlay.Ash }, await server.NextAsync());
        Assert.InRange(play.Time.GetUtcNow() - answered, TimeSpan.FromMilliseconds(between), TimeSpan.FromMilliseconds(between + 300));
        connection.Server(new MarketItemHistoryEvent { Days = { new MarketSales { ItemId = TestPlay.Ash, AveragePrice = 12, Time = "2026-11-29T21:26:18.866391232Z", Quantity = 100 } } });
        Assert.Equal(new MarketItemPricesRequest { ItemId = TestPlay.Ash }, await server.NextAsync());
        Assert.Equal(new DialogLeaveRequest(), await server.NextAsync());
        connection.Server(new ExchangeLeaveEvent());

        var fetched = await server.UntilDoneAsync(going);

        Assert.Equal((1, 1), (fetched.Recorded, fetched.Histories));
        Assert.Equal(TestPlay.MapId, bot.State.MapId);
    }

    [Fact]
    public async Task AStoppedTripKeepsWhatItReadLeavesTheMarketplaceSkipsTheRestAndComesBack()
    {
        CultureInfo.CurrentUICulture = CultureInfo.InvariantCulture;

        var prices = new ItemPrices();
        await using var play = new TestPlay([new MarketObserver(prices, new ItemHistories(prices), new ItemListings(prices), TimeProvider.System)]);
        var trips = new ItemPriceTrips(play.Bots, play.Tables);
        var (connection, bot) = await play.EnterAsync(TestPlay.TreeCell + 14, TestPlay.MapId, _account);
        var server = new Server(play, connection, mapId => mapId is TestPlay.EastMapId ? Marketplaces(253) : TestPlay.Information(300, mapId));
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var going = trips.FetchAsync(TestPlay.Key, [TestPlay.Ash, TestPlay.Chestnut, TestPlay.VitalityRuneId], ItemFetchMode.Prices, stop.Token);

        Assert.Equal(TestPlay.StallElementId, Assert.IsType<InteractiveUseRequest>(await server.NextAsync()).ElementId);
        connection.Server(new InteractiveUsedEvent { ElementId = TestPlay.StallElementId, ActorId = TestPlay.CharacterId, SkillId = 355 });
        connection.Server(new MarketBuyerStartedEvent { Marketplace = new MarketDescriptor { LotSizes = { 1, 10, 100, 1000 }, ItemTypes = { ResourceTypeId } } });
        Assert.Equal(new MarketItemPricesRequest { ItemId = TestPlay.Ash, Follow = true }, await server.NextAsync());
        connection.Server(Listed(TestPlay.Ash, ResourceTypeId, 12, 100, 900, 0));

        // Stopped while the ash's answer is read: the ash is no longer followed, the marketplace left, the runes' never opened.
        await stop.CancelAsync();

        Assert.Equal(new MarketItemPricesRequest { ItemId = TestPlay.Ash }, await server.NextAsync());
        Assert.Equal(new DialogLeaveRequest(), await server.NextAsync());
        connection.Server(new ExchangeLeaveEvent());

        var fetched = await server.UntilDoneAsync(going);

        Assert.Equal((1, 0), (fetched.Recorded, fetched.Skipped.Count));
        Assert.Equal(9L, prices.Find(401, TestPlay.Ash)?.UnitPrice);
        Assert.DoesNotContain(connection.Sent, request => request is MarketItemPricesRequest asked && asked.ItemId != TestPlay.Ash);
        Assert.Single(connection.Sent, request => request is InteractiveUseRequest);
        Assert.Equal([TestPlay.EastMapId, TestPlay.MapId], server.Entered);
        Assert.Equal(TestPlay.MapId, bot.State.MapId);
        Assert.True(trips.CanFetch(TestPlay.Key, out _));
    }

    // The server's side of a trip's journeys: each walk walked, each map entered by a map action, a scroll or the first map's
    // door answered with the map's information, so that a test reads only the marketplaces' requests, whatever way it goes.
    private sealed class Server
    {
        private readonly TestPlay _play;
        private readonly TestConnection _connection;
        private readonly Func<long, MapInformationEvent> _information;
        private int _read;

        public Server(TestPlay play, TestConnection connection, Func<long, MapInformationEvent> information)
        {
            _play = play;
            _connection = connection;
            _information = information;
        }

        // The maps entered, in order.
        public List<long> Entered { get; } = [];

        public async Task<IMessage> NextAsync()
        {
            while (true)
            {
                var request = await TestWalks.SentAsync(_play, _connection, ++_read);

                if (!await AnswerAsync(request))
                    return request;
            }
        }

        // Answers the journeys left, the way back among them, until the trip is over.
        public async Task<T> UntilDoneAsync<T>(Task<T> trip)
        {
            var deadline = _play.Time.GetUtcNow() + TimeSpan.FromMinutes(10);

            while (!trip.IsCompleted)
            {
                Assert.True(_play.Time.GetUtcNow() < deadline, "The trip was not over in 10 minutes of the clock.");

                if (_connection.Sent.Count > _read)
                {
                    var request = _connection.Sent[_read++];

                    Assert.True(await AnswerAsync(request), $"The trip sent {request}, which the test did not expect.");

                    continue;
                }

                _play.Time.Advance(TimeSpan.FromMilliseconds(250));
                await Task.Delay(5, TestContext.Current.CancellationToken);
            }

            return await trip;
        }

        // Answers the request if it is a journey's, the _read-th D3B sent.
        private async Task<bool> AnswerAsync(IMessage request)
        {
            switch (request)
            {
                case MapMovementRequest walk:
                    var to = ((long)walk.MapId, (int)(walk.KeyMovements[^1] & 0xFFF)) switch
                    {
                        (TestPlay.MapId, TestPlay.NorthActionCell) => TestPlay.NorthMapId,
                        (TestPlay.MapId, TestPlay.ActionCell) => TestPlay.EastMapId,
                        (TestPlay.InsideMapId or TestPlay.OtherInsideMapId, TestPlay.OtherActionCell) => TestPlay.MapId,
                        _ => (long?)null,
                    };

                    await TestWalks.WalkedAsync(_play, _connection, _read, to is { } changed ? new MapCurrentEvent { MapId = changed } : null);

                    if (to is { } entered)
                        Enter(entered);

                    return true;
                case MapChangeRequest change:
                    _connection.Server(new MapCurrentEvent { MapId = change.MapId });
                    Enter(change.MapId);

                    return true;
                case InteractiveUseRequest { ElementId: TestPlay.DoorElementId }:
                    _connection.Server(new InteractiveUsedEvent { ActorId = TestPlay.CharacterId, ElementId = TestPlay.DoorElementId, SkillId = 184 });
                    _connection.Server(new MapCurrentEvent { MapId = TestPlay.InsideMapId });
                    Enter(TestPlay.InsideMapId);

                    return true;
                default:
                    return false;
            }
        }

        private void Enter(long mapId)
        {
            Entered.Add(mapId);
            _connection.Client(new MapInformationRequest { MapId = (int)mapId });
            _connection.Server(_information(mapId));
        }
    }
}
