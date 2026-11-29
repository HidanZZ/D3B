using System.Globalization;
using D3B.Bot.Activities;
using D3B.Bot.Characters;
using D3B.Bot.Runtime;
using D3B.Bot.Smithmagic;
using D3B.Bot.Tests.Movement;
using D3B.Bot.Tests.Runtime;
using D3B.Data.Tests;
using D3B.Protocol.Game;
using Google.Protobuf;

namespace D3B.Bot.Tests.Smithmagic;

/// <summary>A run lacking a rune: stopped as before, or, its setup restocking, out to the runes' marketplace and back (D594).</summary>
public sealed class SmithmagicRestockTests : IDisposable
{
    private const int AmuletUid = 900;
    private const int WorkshopSkill = 168;
    private const int WorkshopInstance = 523_832;
    private const int OfferUid = 5_269;
    private const int BoughtUid = 600;
    private const long Carried = 100_000;

    private readonly TemporaryDirectory _directory = new();

    public void Dispose()
    {
        _directory.Dispose();
    }

    private static ObjectItem Amulet(int vitality, int chance)
    {
        var item = new ObjectItem { Uid = AmuletUid, ItemId = TestPlay.AmuletId, Quantity = 1 };

        item.Effects.Add(new ObjectEffect { ActionId = TestPlay.VitalityEffect, Integer = vitality });
        item.Effects.Add(new ObjectEffect { ActionId = TestPlay.ChanceEffect, Integer = chance });

        return item;
    }

    private static SmithmagicSetup Setup(RestockSetup restock)
    {
        return new SmithmagicSetup
        {
            ItemId = TestPlay.AmuletId,
            Lines = [new() { Characteristic = 11, Floor = 20 }, new() { Characteristic = 13, Floor = 20 }],
            Restock = restock,
        };
    }

    private SmithmagicActivity Activity(TestPlay play, RestockSetup restock, TestItemPrices? prices = null)
    {
        var setups = new SmithmagicSetups(_directory.Combine(Guid.NewGuid().ToString("N")));

        setups.Save(Setup(restock));

        return new SmithmagicActivity(play.Tables, setups, prices);
    }

    // What is on the workshop's map: the tree the tests list as the workshop, its skill offered.
    private static MapInformationEvent Workshop(int cell)
    {
        var information = TestPlay.Information(cell);

        information.InteractiveElements.Add(new InteractiveElement
        {
            ElementId = TestPlay.TreeElementId,
            InteractiveId = 120,
            OnCurrentMap = true,
            EnabledSkills = { new InteractiveSkill { SkillId = WorkshopSkill, InstanceId = WorkshopInstance } },
        });

        return information;
    }

    // What is on the marketplace's map: the bush the tests list as the runes' marketplace.
    private static MapInformationEvent Marketplace(int cell)
    {
        var information = TestPlay.Information(cell, TestPlay.EastMapId);

        information.InteractiveElements.Add(new InteractiveElement
        {
            ElementId = TestPlay.BushElementId,
            InteractiveId = 318,
            OnCurrentMap = true,
            EnabledSkills = { new InteractiveSkill { SkillId = 355, InstanceId = TestPlay.MarketplaceInstanceId } },
        });

        return information;
    }

    // The bags: every rune but the Pa Vi, which DofusFM chooses for vitality 16 of 20, unless some were bought, and the amulet when it is out.
    private static InventoryContentEvent Bags(bool withAmulet, int bought = 0)
    {
        var inventory = new InventoryContentEvent { Kamas = Carried };

        if (bought > 0)
            inventory.Objects.Add(new InventoryObject { Item = new ObjectItem { Uid = BoughtUid, ItemId = TestPlay.PaVitalityRuneId, Quantity = bought }, Position = InventoryItem.NotWorn });

        inventory.Objects.Add(new[] { (501, TestPlay.VitalityRuneId), (503, TestPlay.RaVitalityRuneId), (504, TestPlay.ChanceRuneId), (505, TestPlay.PaChanceRuneId) }
            .Select(rune => new InventoryObject { Item = new ObjectItem { Uid = rune.Item1, ItemId = rune.Item2, Quantity = 10 }, Position = InventoryItem.NotWorn }));

        if (withAmulet)
            inventory.Objects.Add(new InventoryObject { Item = Amulet(16, 20), Position = InventoryItem.NotWorn });

        return inventory;
    }

    private static ExchangeObjectsAddedEvent ItemIn()
    {
        var added = new ExchangeObjectsAddedEvent { MagicPool = 0 };

        added.Objects.Add(new InventoryObject { Item = Amulet(16, 20), Position = InventoryItem.NotWorn });

        return added;
    }

    /// <summary>The player opened the workshop, the tree of <see cref="TestPlay.MapId"/>, standing beside it, and put the amulet in.</summary>
    private static async Task<(TestConnection Connection, BotActor Bot)> InTheWorkshopAsync(TestPlay play)
    {
        var (connection, bot) = await play.EnterAsync(TestPlay.TreeCell + 14);

        connection.Server(Workshop(TestPlay.TreeCell + 14));
        connection.Server(Bags(withAmulet: false));
        connection.Server(new WorkshopStartedEvent { SkillId = WorkshopSkill });
        connection.Server(ItemIn());
        await bot.ProcessedAsync();

        return (connection, bot);
    }

    private static MarketItemPricesEvent Listed(params long[] prices)
    {
        return new MarketItemPricesEvent { ItemId = TestPlay.PaVitalityRuneId, ItemType = TestPlay.RuneType, Offers = { new MarketOffer { ItemId = TestPlay.PaVitalityRuneId, Prices = { prices }, Uid = OfferUid } } };
    }

    [Fact]
    public async Task ARuneLackingStopsTheRunAsBeforeWhenItsSetupDoesNotRestock()
    {
        await using var play = new TestPlay();
        var (connection, bot) = await InTheWorkshopAsync(play);
        var activity = Activity(play, new RestockSetup());
        var run = bot.StartActivity(activity);

        Assert.Equal(ActivityOutcome.Failed, await TestWalks.AdvanceUntilDoneAsync(play.Time, run.Completion));
        Assert.Empty(connection.Sent);
        Assert.Contains("unavailable", Assert.IsType<ActivityException>(run.Failure).Message, StringComparison.Ordinal);
        Assert.Equal(SmithmagicEnd.Paused, activity.Session.End);
        Assert.NotNull(bot.State.Workshop?.Item);
    }

    [Fact]
    public async Task ARunLackingARuneLeavesTheWorkshopBuysItWithinItsCapComesBackPutsTheItemInAndGoesOn()
    {
        await using var play = new TestPlay();
        var (connection, bot) = await InTheWorkshopAsync(play);
        var prices = new TestItemPrices();

        // Seen at 1,000 before: the automatic cap is 1,200 a rune. Twenty lacking: two lots of ten at 10,500 cost less than twenty of one.
        prices.Set(TestPlay.PaVitalityRuneId, 1_000);

        var activity = Activity(play, new RestockSetup { Enabled = true, Quantity = 20 }, prices);
        var run = bot.StartActivity(activity);
        var trip = new Trip(play, connection);

        // Out of the workshop: the amulet back in the bags.
        Assert.Equal(new DialogLeaveRequest(), await trip.NextAsync());
        Assert.Equal(RestockPhase.Leaving, activity.Session.Restocking?.Phase);
        connection.Server(new ExchangeLeaveEvent());
        connection.Server(Bags(withAmulet: true));

        await trip.ToTheMarketplaceAsync();

        // Listed once to choose the lot, then again before each lot.
        Assert.Equal(new MarketItemPricesRequest { ItemId = TestPlay.PaVitalityRuneId, Follow = true }, await trip.NextAsync());
        connection.Server(Listed(1_100, 10_500, 0, 0));
        Assert.Equal(new MarketItemPricesRequest { ItemId = TestPlay.PaVitalityRuneId }, await trip.NextAsync());

        await trip.BuyAsync(Listed(1_100, 10_500, 0, 0), new ObjectAddedEvent { Object = new InventoryObject { Item = new ObjectItem { Uid = BoughtUid, ItemId = TestPlay.PaVitalityRuneId, Quantity = 10 }, Position = InventoryItem.NotWorn } }, Carried - 10_500);
        Assert.Equal((RestockPhase.Buying, (int?)TestPlay.PaVitalityRuneId, 2), (activity.Session.Restocking!.Phase, activity.Session.Restocking.Rune, activity.Session.Restocking.Lots));
        Assert.Equal("Restocking: buying {0}, lot {1} of {2}", activity.Report!.Doing.Format.In(CultureInfo.InvariantCulture));
        await trip.BuyAsync(Listed(1_100, 10_500, 0, 0), new ObjectQuantityEvent { Object = new ObjectQuantity { Uid = BoughtUid, Quantity = 20 } }, Carried - 21_000);

        await trip.BackAsync(bought: 20);

        // In the workshop again with the amulet: the run goes on with the runes bought.
        Assert.Equal(BoughtUid, Assert.IsType<ExchangeObjectUseInWorkshopRequest>(await trip.NextAsync()).Uid);
        connection.Server(new SmithmagicResultEvent { Result = SmithmagicResult.Success, Details = new SmithmagicDetails { Item = Amulet(20, 20), MagicPool = 0 } });

        Assert.Equal(ActivityOutcome.Done, await TestWalks.AdvanceUntilDoneAsync(play.Time, run.Completion));

        var session = activity.Session;

        // The purchases apart from the rune used, counted at its price.
        Assert.Equal((21_000L, 1_000L), (session.KamasBought, session.KamasSpent));
        Assert.Equal([(TestPlay.PaVitalityRuneId, 10, 10_500L), (TestPlay.PaVitalityRuneId, 10, 10_500L)], session.Purchases.Select(purchase => (purchase.Rune, purchase.Quantity, purchase.Paid)));
        Assert.Null(session.Restocking);
        Assert.Equal(SmithmagicEnd.Done, session.End);
        Assert.Equal(2, connection.Sent.Count(request => request is MarketBuyRequest));
    }

    [Fact]
    public async Task ARuneListedAboveItsCapIsNotBoughtAndTheRunEndsBackInTheWorkshopSayingWhy()
    {
        await using var play = new TestPlay();
        var (connection, bot) = await InTheWorkshopAsync(play);
        var prices = new TestItemPrices();

        prices.Set(TestPlay.PaVitalityRuneId, 1_000);

        var activity = Activity(play, new RestockSetup { Enabled = true, Quantity = 20 }, prices);
        var run = bot.StartActivity(activity);
        var trip = new Trip(play, connection);

        await trip.NextAsync();
        connection.Server(new ExchangeLeaveEvent());
        connection.Server(Bags(withAmulet: true));
        await trip.ToTheMarketplaceAsync();

        // 1,500 a rune now, above the cap of 1,200: nothing bought.
        await trip.NextAsync();
        connection.Server(Listed(1_500, 15_000, 0, 0));
        await trip.NextAsync();
        await trip.BackAsync();

        Assert.Equal(ActivityOutcome.Stopped, await TestWalks.AdvanceUntilDoneAsync(play.Time, run.Completion));
        Assert.DoesNotContain(connection.Sent, request => request is MarketBuyRequest);
        Assert.Equal((SmithmagicEnd.Restock, (RestockEnd?)RestockEnd.TooExpensive), (activity.Session.End, activity.Session.RestockEnd));
        Assert.Equal("Stopped after {0} runes: {1} costs more than its cap", activity.Report!.Ended!.Format.In(CultureInfo.InvariantCulture));
        Assert.Equal(AmuletUid, bot.State.Workshop?.Item?.InstanceId);
    }

    [Fact]
    public async Task ARuneOfNoKnownPriceToCapItAutomaticallyIsNotWorthTheTrip()
    {
        await using var play = new TestPlay();
        var (connection, bot) = await InTheWorkshopAsync(play);
        var activity = Activity(play, new RestockSetup { Enabled = true, Quantity = 20 }, new TestItemPrices());
        var run = bot.StartActivity(activity);

        Assert.Equal(ActivityOutcome.Stopped, await TestWalks.AdvanceUntilDoneAsync(play.Time, run.Completion));
        Assert.Empty(connection.Sent);
        Assert.Equal((SmithmagicEnd.Restock, (RestockEnd?)RestockEnd.NoPrice), (activity.Session.End, activity.Session.RestockEnd));
        Assert.Equal(AmuletUid, bot.State.Workshop?.Item?.InstanceId);
    }

    [Fact]
    public async Task TheSpendingLimitStopsThePurchasesAndEndsTheRun()
    {
        await using var play = new TestPlay();
        var (connection, bot) = await InTheWorkshopAsync(play);
        var prices = new TestItemPrices();

        prices.Set(TestPlay.PaVitalityRuneId, 1_000);

        // 15,000 to spend: the first lot of 10,500, then 4,500 left, which the second cannot be paid with.
        var activity = Activity(play, new RestockSetup { Enabled = true, Quantity = 20, SpendLimit = 15_000 }, prices);
        var run = bot.StartActivity(activity);
        var trip = new Trip(play, connection);

        await trip.NextAsync();
        connection.Server(new ExchangeLeaveEvent());
        connection.Server(Bags(withAmulet: true));
        await trip.ToTheMarketplaceAsync();
        await trip.NextAsync();
        connection.Server(Listed(1_100, 10_500, 0, 0));
        await trip.NextAsync();
        await trip.BuyAsync(Listed(1_100, 10_500, 0, 0), new ObjectAddedEvent { Object = new InventoryObject { Item = new ObjectItem { Uid = BoughtUid, ItemId = TestPlay.PaVitalityRuneId, Quantity = 10 }, Position = InventoryItem.NotWorn } }, Carried - 10_500);

        Assert.Equal(new MarketItemPricesRequest { ItemId = TestPlay.PaVitalityRuneId, Follow = true }, await trip.NextAsync());
        connection.Server(Listed(1_100, 10_500, 0, 0));
        Assert.Equal(new MarketItemPricesRequest { ItemId = TestPlay.PaVitalityRuneId }, await trip.NextAsync());
        await trip.BackAsync(bought: 10);

        Assert.Equal(ActivityOutcome.Stopped, await TestWalks.AdvanceUntilDoneAsync(play.Time, run.Completion));
        Assert.Equal(1, connection.Sent.Count(request => request is MarketBuyRequest));
        Assert.Equal((RestockEnd.SpendLimit, 10_500L), (activity.Session.RestockEnd!.Value, activity.Session.KamasBought));
        Assert.Equal([0L, TestPlay.PaVitalityRuneId, 10_500], activity.Report!.Ended!.Values.Select(value => value.Id));
    }

    [Fact]
    public async Task TheMarketplaceClosingDuringAPurchaseEndsTheRunWhereItStands()
    {
        await using var play = new TestPlay();
        var (connection, bot) = await InTheWorkshopAsync(play);
        var prices = new TestItemPrices();

        prices.Set(TestPlay.PaVitalityRuneId, 1_000);

        var activity = Activity(play, new RestockSetup { Enabled = true, Quantity = 20 }, prices);
        var run = bot.StartActivity(activity);
        var trip = new Trip(play, connection);

        await trip.NextAsync();
        connection.Server(new ExchangeLeaveEvent());
        connection.Server(Bags(withAmulet: true));
        await trip.ToTheMarketplaceAsync();
        await trip.NextAsync();
        connection.Server(Listed(1_100, 10_500, 0, 0));
        await trip.NextAsync();
        await trip.NextAsync();
        connection.Server(Listed(1_100, 10_500, 0, 0));
        Assert.IsType<MarketBuyRequest>(await trip.NextAsync());
        connection.Server(new ExchangeLeaveEvent());

        Assert.Equal(ActivityOutcome.Failed, await TestWalks.AdvanceUntilDoneAsync(play.Time, run.Completion));

        var sent = connection.Sent.Count;

        play.Time.Advance(TimeSpan.FromMinutes(1));
        await bot.ProcessedAsync();

        Assert.Equal(sent, connection.Sent.Count);
        Assert.True(Assert.IsType<ActivityException>(run.Failure).IsFinal);
        Assert.Equal((SmithmagicEnd.Restock, (RestockEnd?)RestockEnd.Closed), (activity.Session.End, activity.Session.RestockEnd));
        Assert.Null(activity.Session.Restocking);
        Assert.Equal(TestPlay.EastMapId, bot.State.MapId);
        Assert.True(bot.State.Inventory.ContainsKey(AmuletUid));
    }

    /// <summary>The server's side of a restock's trip: the walks walked, the maps entered, the marketplace and workshop opened.</summary>
    private sealed class Trip
    {
        private readonly TestPlay _play;
        private readonly TestConnection _connection;
        private int _read;

        public Trip(TestPlay play, TestConnection connection)
        {
            _play = play;
            _connection = connection;
        }

        /// <summary>The next request past the walks, each walked and confirmed.</summary>
        public async Task<IMessage> NextAsync()
        {
            while (true)
            {
                var request = await TestWalks.SentAsync(_play, _connection, ++_read);

                if (request is not MapMovementRequest)
                    return request;

                await TestWalks.WalkedAsync(_play, _connection, _read);
            }
        }

        /// <summary>To the east map, by the map action, then the marketplace opened.</summary>
        public async Task ToTheMarketplaceAsync()
        {
            Assert.Equal(TestPlay.ActionCell, await TestWalks.WalkedAsync(_play, _connection, ++_read, new MapCurrentEvent { MapId = TestPlay.EastMapId }));
            _connection.Server(Marketplace(253));

            var use = Assert.IsType<InteractiveUseRequest>(await NextAsync());

            Assert.Equal((TestPlay.BushElementId, TestPlay.MarketplaceInstanceId), (use.ElementId, use.SkillInstanceId));
            _connection.Server(new InteractiveUsedEvent { ElementId = TestPlay.BushElementId, ActorId = TestPlay.CharacterId, SkillId = 355 });
            _connection.Server(new MarketBuyerStartedEvent { Marketplace = new MarketDescriptor { LotSizes = { 1, 10, 100, 1000 }, ItemTypes = { TestPlay.RuneType } } });
        }

        /// <summary>A lot listed again, then bought: the server's answers in the capture's order.</summary>
        public async Task BuyAsync(MarketItemPricesEvent listed, IMessage stack, long kamas)
        {
            Assert.Equal(new MarketItemPricesRequest { ItemId = listed.ItemId, Follow = true }, await NextAsync());
            _connection.Server(listed);

            var buy = Assert.IsType<MarketBuyRequest>(await NextAsync());

            Assert.Equal((10, OfferUid, listed.Offers[0].Prices[1]), (buy.Quantity, buy.Uid, buy.Price));
            _connection.Server(new KamasUpdateEvent { Kamas = kamas });
            _connection.Server(stack);
            _connection.Server(new MarketBuyResultEvent { Uid = OfferUid, Success = true });
            Assert.Equal(new MarketItemPricesRequest { ItemId = listed.ItemId }, await NextAsync());
        }

        /// <summary>The marketplace left, back west to the workshop's map, the workshop opened and the amulet put in.</summary>
        public async Task BackAsync(int bought = 0)
        {
            Assert.Equal(new DialogLeaveRequest(), await NextAsync());
            _connection.Server(new ExchangeLeaveEvent());

            Assert.Equal(new MapChangeRequest { MapId = (int)TestPlay.MapId }, await NextAsync());
            _connection.Server(new MapCurrentEvent { MapId = TestPlay.MapId });
            _connection.Client(new MapInformationRequest { MapId = TestPlay.MapId });
            _connection.Server(Workshop(279));

            var use = Assert.IsType<InteractiveUseRequest>(await NextAsync());

            Assert.Equal((TestPlay.TreeElementId, WorkshopInstance), (use.ElementId, use.SkillInstanceId));
            _connection.Server(new InteractiveUsedEvent { ElementId = TestPlay.TreeElementId, ActorId = TestPlay.CharacterId, SkillId = WorkshopSkill });
            _connection.Server(Bags(withAmulet: true, bought));
            _connection.Server(new WorkshopStartedEvent { SkillId = WorkshopSkill });

            Assert.Equal(new ExchangeObjectMoveRequest { Uid = AmuletUid, Quantity = 1 }, await NextAsync());
            _connection.Server(ItemIn());
        }
    }
}
