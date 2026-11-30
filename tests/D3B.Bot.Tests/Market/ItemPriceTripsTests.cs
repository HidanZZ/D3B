using System.Globalization;
using D3B.Bot.Market;
using D3B.Bot.Network;
using D3B.Bot.Tests.Movement;
using D3B.Bot.Tests.Runtime;
using D3B.Bot.Tests.Smithmagic;
using D3B.Protocol.Game;
using Google.Protobuf;

namespace D3B.Bot.Tests.Market;

/// <summary>The prices of any items read on one trip through the nearest marketplace of each kind they need, and back once (D597).</summary>
public sealed class ItemPriceTripsTests
{
    private const int ResourceTypeId = 38;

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

    private static MarketItemPricesEvent Listed(int itemId, int typeId, params long[] prices)
    {
        return new MarketItemPricesEvent { ItemId = itemId, ItemType = typeId, Offers = { new MarketOffer { ItemId = itemId, Prices = { prices }, Uid = 1 } } };
    }

    [Fact]
    public async Task ARunesAndAResourcesMarketplaceAreVisitedOnOneTripThatComesBackOnce()
    {
        CultureInfo.CurrentUICulture = CultureInfo.InvariantCulture;

        var prices = new ItemPrices();
        await using var play = new TestPlay([new MarketObserver(prices, TimeProvider.System)]);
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

        var going = trips.FetchAsync(TestPlay.Key, [TestPlay.VitalityRuneId, TestPlay.Ash, TestPlay.ChanceRuneId], TestContext.Current.CancellationToken);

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
        connection.Client(new MapInformationRequest { MapId = TestPlay.MapId });
        connection.Server(TestPlay.Information(279));

        Assert.Equal(3, await TestWalks.AdvanceUntilDoneAsync(play.Time, going));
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

        var refused = await Assert.ThrowsAsync<InvalidOperationException>(() => trips.FetchAsync(TestPlay.Key, [TestPlay.VitalityRuneId], TestContext.Current.CancellationToken));

        Assert.Equal("The character is not connected.", refused.Message);
    }

    [Fact]
    public async Task ItemsNoKnownMarketplaceSellsAreRefusedWithoutLeaving()
    {
        CultureInfo.CurrentUICulture = CultureInfo.InvariantCulture;

        await using var play = new TestPlay();
        var trips = new ItemPriceTrips(play.Bots, play.Tables);
        var (connection, _) = await play.EnterAsync(TestPlay.TreeCell + 14);

        var refused = await Assert.ThrowsAsync<InvalidOperationException>(() => trips.FetchAsync(TestPlay.Key, [TestPlay.QuestObject, 999_999], TestContext.Current.CancellationToken));

        Assert.Equal("No marketplace D3B knows sells these items.", refused.Message);
        Assert.Empty(connection.Sent);
    }
}
