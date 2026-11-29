using System.Globalization;
using D3B.Bot.Activities;
using D3B.Bot.Characters;
using D3B.Bot.Market;
using D3B.Bot.Smithmagic;
using D3B.Bot.Tests.Movement;
using D3B.Bot.Tests.Runtime;
using D3B.Data.Tests;
using D3B.Protocol.Game;

namespace D3B.Bot.Tests.Smithmagic;

/// <summary>A run lacking a rune: stopped as before, or, its setup restocking, out to the runes' marketplace and back, the setup's other prices read there (D594, D595).</summary>
public sealed class SmithmagicRestockTests : IDisposable
{
    private const int AmuletUid = TestRuneTrip.AmuletUid;
    private const int BoughtUid = TestRuneTrip.BoughtUid;
    private const long Carried = TestRuneTrip.Carried;

    // The setup's runes the restock reads once its purchases are over: all but the Pa Vi, which it listed to buy.
    private static readonly int[] _others = [TestPlay.VitalityRuneId, TestPlay.RaVitalityRuneId, TestPlay.ChanceRuneId, TestPlay.PaChanceRuneId, TestPlay.RaChanceRuneId, TestPlay.MovementRuneId];

    private readonly TemporaryDirectory _directory = new();

    public void Dispose()
    {
        _directory.Dispose();
    }

    // The prices refreshed before a run are the price trip's tests: these runs start with the prices they have.
    private static SmithmagicSetup Setup(RestockSetup restock)
    {
        return new SmithmagicSetup
        {
            ItemId = TestPlay.AmuletId,
            Lines = [new() { Characteristic = 11, Floor = 20 }, new() { Characteristic = 13, Floor = 20 }],
            Restock = restock,
            RefreshPrices = false,
        };
    }

    private static MarketItemPricesEvent Listed(params long[] prices)
    {
        return TestRuneTrip.Listed(TestPlay.PaVitalityRuneId, prices);
    }

    private SmithmagicActivity Activity(TestPlay play, RestockSetup restock, TestItemPrices? prices = null)
    {
        var setups = new SmithmagicSetups(_directory.Combine(Guid.NewGuid().ToString("N")));

        setups.Save(Setup(restock));

        return new SmithmagicActivity(play.Tables, setups, prices);
    }

    [Fact]
    public async Task ARuneLackingStopsTheRunAsBeforeWhenItsSetupDoesNotRestock()
    {
        await using var play = new TestPlay();
        var (connection, bot) = await TestRuneTrip.InTheWorkshopAsync(play);
        var activity = Activity(play, new RestockSetup());
        var run = bot.StartActivity(activity);

        Assert.Equal(ActivityOutcome.Failed, await TestWalks.AdvanceUntilDoneAsync(play.Time, run.Completion));
        Assert.Empty(connection.Sent);
        Assert.Contains("unavailable", Assert.IsType<ActivityException>(run.Failure).Message, StringComparison.Ordinal);
        Assert.Equal(SmithmagicEnd.Paused, activity.Session.End);
        Assert.NotNull(bot.State.Workshop?.Item);
    }

    [Fact]
    public async Task ARunLackingARuneLeavesTheWorkshopBuysItWithinItsCapReadsTheSetupsOtherPricesComesBackPutsTheItemInAndGoesOn()
    {
        await using var play = new TestPlay();
        var (connection, bot) = await TestRuneTrip.InTheWorkshopAsync(play);
        var prices = new TestItemPrices();

        // Seen at 1,000 before: the automatic cap is 1,200 a rune. Twenty lacking: two lots of ten at 10,500 cost less than twenty of one.
        prices.Set(TestPlay.PaVitalityRuneId, 1_000);

        var activity = Activity(play, new RestockSetup { Enabled = true, Quantity = 20 }, prices);
        var run = bot.StartActivity(activity);
        var trip = new TestRuneTrip(play, connection);

        // Out of the workshop, a trip that buys: the amulet back in the bags.
        await trip.LeaveTheWorkshopAsync();
        Assert.True(activity.Session.Trip is { Buys: true, Phase: MarketTripPhase.Leaving or MarketTripPhase.Travelling });

        await trip.ToTheMarketplaceAsync();

        // Listed once to choose the lot, then again before each lot.
        Assert.Equal(new MarketItemPricesRequest { ItemId = TestPlay.PaVitalityRuneId, Follow = true }, await trip.NextAsync());
        connection.Server(Listed(1_100, 10_500, 0, 0));
        Assert.Equal(new MarketItemPricesRequest { ItemId = TestPlay.PaVitalityRuneId }, await trip.NextAsync());

        await trip.BuyAsync(Listed(1_100, 10_500, 0, 0), new ObjectAddedEvent { Object = new InventoryObject { Item = new ObjectItem { Uid = BoughtUid, ItemId = TestPlay.PaVitalityRuneId, Quantity = 10 }, Position = InventoryItem.NotWorn } }, Carried - 10_500);
        Assert.Equal((MarketTripPhase.Buying, (int?)TestPlay.PaVitalityRuneId, 2), (activity.Session.Trip!.Phase, activity.Session.Trip.Item, activity.Session.Trip.Total));
        Assert.Equal("Restocking: buying {0}, lot {1} of {2}", activity.Report!.Doing.Format.In(CultureInfo.InvariantCulture));
        await trip.BuyAsync(Listed(1_100, 10_500, 0, 0), new ObjectQuantityEvent { Object = new ObjectQuantity { Uid = BoughtUid, Quantity = 20 } }, Carried - 21_000);

        // Then every other rune of the setup has its price read, so that its costs stay fresh.
        await trip.ReadAsync(new Dictionary<int, long> { [TestPlay.ChanceRuneId] = 90 }, _others);
        await trip.BackAsync(bought: 20);

        // In the workshop again with the amulet: the run goes on with the runes bought.
        Assert.Equal(BoughtUid, Assert.IsType<ExchangeObjectUseInWorkshopRequest>(await trip.NextAsync()).Uid);
        connection.Server(new SmithmagicResultEvent { Result = SmithmagicResult.Success, Details = new SmithmagicDetails { Item = TestRuneTrip.Amulet(20, 20), MagicPool = 0 } });

        Assert.Equal(ActivityOutcome.Done, await TestWalks.AdvanceUntilDoneAsync(play.Time, run.Completion));

        var session = activity.Session;

        // The purchases apart from the rune used, counted at its price.
        Assert.Equal((21_000L, 1_000L), (session.KamasBought, session.KamasSpent));
        Assert.Equal([(TestPlay.PaVitalityRuneId, 10, 10_500L), (TestPlay.PaVitalityRuneId, 10, 10_500L)], session.Purchases.Select(purchase => (purchase.Rune, purchase.Quantity, purchase.Paid)));
        Assert.Null(session.Trip);
        Assert.Equal(SmithmagicEnd.Done, session.End);
        Assert.Equal(2, connection.Sent.Count(request => request is MarketBuyRequest));
    }

    [Fact]
    public async Task ARuneListedAboveItsCapIsNotBoughtAndTheRunEndsBackInTheWorkshopSayingWhy()
    {
        await using var play = new TestPlay();
        var (connection, bot) = await TestRuneTrip.InTheWorkshopAsync(play);
        var prices = new TestItemPrices();

        prices.Set(TestPlay.PaVitalityRuneId, 1_000);

        var activity = Activity(play, new RestockSetup { Enabled = true, Quantity = 20 }, prices);
        var run = bot.StartActivity(activity);
        var trip = new TestRuneTrip(play, connection);

        await trip.LeaveTheWorkshopAsync();
        await trip.ToTheMarketplaceAsync();

        // 1,500 a rune now, above the cap of 1,200: nothing bought.
        await trip.NextAsync();
        connection.Server(Listed(1_500, 15_000, 0, 0));
        await trip.NextAsync();
        await trip.ReadAsync(new Dictionary<int, long>(), _others);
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
        var (connection, bot) = await TestRuneTrip.InTheWorkshopAsync(play);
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
        var (connection, bot) = await TestRuneTrip.InTheWorkshopAsync(play);
        var prices = new TestItemPrices();

        prices.Set(TestPlay.PaVitalityRuneId, 1_000);

        // 15,000 to spend: the first lot of 10,500, then 4,500 left, which the second cannot be paid with.
        var activity = Activity(play, new RestockSetup { Enabled = true, Quantity = 20, SpendLimit = 15_000 }, prices);
        var run = bot.StartActivity(activity);
        var trip = new TestRuneTrip(play, connection);

        await trip.LeaveTheWorkshopAsync();
        await trip.ToTheMarketplaceAsync();
        await trip.NextAsync();
        connection.Server(Listed(1_100, 10_500, 0, 0));
        await trip.NextAsync();
        await trip.BuyAsync(Listed(1_100, 10_500, 0, 0), new ObjectAddedEvent { Object = new InventoryObject { Item = new ObjectItem { Uid = BoughtUid, ItemId = TestPlay.PaVitalityRuneId, Quantity = 10 }, Position = InventoryItem.NotWorn } }, Carried - 10_500);

        Assert.Equal(new MarketItemPricesRequest { ItemId = TestPlay.PaVitalityRuneId, Follow = true }, await trip.NextAsync());
        connection.Server(Listed(1_100, 10_500, 0, 0));
        Assert.Equal(new MarketItemPricesRequest { ItemId = TestPlay.PaVitalityRuneId }, await trip.NextAsync());
        await trip.ReadAsync(new Dictionary<int, long>(), _others);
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
        var (connection, bot) = await TestRuneTrip.InTheWorkshopAsync(play);
        var prices = new TestItemPrices();

        prices.Set(TestPlay.PaVitalityRuneId, 1_000);

        var activity = Activity(play, new RestockSetup { Enabled = true, Quantity = 20 }, prices);
        var run = bot.StartActivity(activity);
        var trip = new TestRuneTrip(play, connection);

        await trip.LeaveTheWorkshopAsync();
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
        Assert.Null(activity.Session.Trip);
        Assert.Equal(TestPlay.EastMapId, bot.State.MapId);
        Assert.True(bot.State.Inventory.ContainsKey(AmuletUid));
    }
}
