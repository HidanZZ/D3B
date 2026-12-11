using D3B.Bot.Activities;
using D3B.Bot.Market;
using D3B.Bot.Network;
using D3B.Bot.Smithmagic;
using D3B.Bot.Tests.Movement;
using D3B.Bot.Tests.Runtime;
using D3B.Data.Tests;
using D3B.Protocol.Game;

namespace D3B.Bot.Tests.Smithmagic;

/// <summary>The runes' prices read on a trip to the nearest runes' marketplace and back: asked by the app of an idle bot, before a run's first rune when they are too old, or between two runes (D622).</summary>
public sealed class SmithmagicPriceTripTests : IDisposable
{
    private static readonly GameAccount _account = TestPlay.Account with { ServerId = 401 };

    private readonly TemporaryDirectory _directory = new();

    public void Dispose()
    {
        _directory.Dispose();
    }

    private static TestItemPrices Prices(DateTimeOffset seenAt)
    {
        var prices = new TestItemPrices();

        foreach (var rune in TestRuneTrip.AmuletRunes)
            prices.Set(rune, 100, seenAt);

        return prices;
    }

    // The amulet's vitality and chance raised to 20, the prices refreshed before a run when older than 12 hours, as a setup has it unless told.
    private SmithmagicActivity Activity(TestPlay play, TestItemPrices prices)
    {
        var setups = new SmithmagicSetups(_directory.Combine(Guid.NewGuid().ToString("N")));

        setups.Save(new SmithmagicSetup { ItemId = TestPlay.AmuletId, Lines = [new() { Characteristic = 11, Floor = 20 }, new() { Characteristic = 13, Floor = 20 }] });

        return new SmithmagicActivity(play.Tables, setups, prices);
    }

    [Fact]
    public async Task AnIdleCharacterGoesToTheRunesMarketplaceReadsEachPriceOnceAndComesBackToItsMap()
    {
        var prices = new ItemPrices();
        await using var play = new TestPlay([new MarketObserver(prices, new ItemHistories(prices), new ItemListings(prices), TimeProvider.System)]);
        var trips = new PriceTrips(play.Bots, play.Tables);
        var (connection, bot) = await play.EnterAsync(TestPlay.TreeCell + 14, TestPlay.MapId, _account);
        var trip = new TestRuneTrip(play, connection);

        Assert.Null(trips.BlockOf(TestPlay.Key));

        var going = trips.RunAsync(TestPlay.Key, [TestPlay.VitalityRuneId, TestPlay.ChanceRuneId, TestPlay.VitalityRuneId], TestContext.Current.CancellationToken);

        // Not in a dialog: straight to the marketplace, the bot busy meanwhile.
        await trip.ToTheMarketplaceAsync();
        Assert.Equal(PriceTripBlock.Busy, trips.BlockOf(TestPlay.Key));

        await trip.ReadAsync(new Dictionary<int, long> { [TestPlay.VitalityRuneId] = 150, [TestPlay.ChanceRuneId] = 90 }, TestPlay.VitalityRuneId, TestPlay.ChanceRuneId);
        await trip.BackToTheMapAsync(TestPlay.Information(279));

        Assert.Equal(new MarketTripResult(null, false, 2, 2), await TestWalks.AdvanceUntilDoneAsync(play.Time, going));
        Assert.Equal(TestPlay.MapId, bot.State.MapId);
        Assert.Equal((150L, 90L), (prices.Find(401, TestPlay.VitalityRuneId)?.UnitPrice ?? 0, prices.Find(401, TestPlay.ChanceRuneId)?.UnitPrice ?? 0));
        Assert.Null(trips.StepOf(TestPlay.Key));
        Assert.Null(trips.BlockOf(TestPlay.Key));
        Assert.DoesNotContain(connection.Sent, request => request is MarketBuyRequest);
    }

    [Fact]
    public async Task FromAWorkshopThePriceTripPutsTheSameItemBackInTheSameWorkshop()
    {
        await using var play = new TestPlay();
        var trips = new PriceTrips(play.Bots, play.Tables);
        var (connection, bot) = await TestRuneTrip.InTheWorkshopAsync(play, bought: 10);
        var trip = new TestRuneTrip(play, connection);
        var going = trips.RunAsync(TestPlay.Key, [TestPlay.VitalityRuneId], TestContext.Current.CancellationToken);

        await trip.LeaveTheWorkshopAsync(bought: 10);
        Assert.True(trips.StepOf(TestPlay.Key) is { Buys: false, Phase: MarketTripPhase.Leaving or MarketTripPhase.Travelling });
        await trip.ToTheMarketplaceAsync();
        await trip.ReadAsync(new Dictionary<int, long> { [TestPlay.VitalityRuneId] = 150 }, TestPlay.VitalityRuneId);
        await trip.BackAsync(bought: 10);

        Assert.Equal(new MarketTripResult(null, false, 1, 1), await TestWalks.AdvanceUntilDoneAsync(play.Time, going));
        Assert.Equal(TestRuneTrip.AmuletUid, bot.State.Workshop?.Item?.InstanceId);
    }

    [Fact]
    public async Task WithNoRunesMarketplaceWithinReachThePriceTripDoesNotLeave()
    {
        await using var play = new TestPlay();
        var trips = new PriceTrips(play.Bots, play.Tables);
        var (connection, _) = await play.EnterAsync(300, TestPlay.HavenBagMapId);

        var result = await TestWalks.AdvanceUntilDoneAsync(play.Time, trips.RunAsync(TestPlay.Key, [TestPlay.VitalityRuneId], TestContext.Current.CancellationToken));

        Assert.Equal(new MarketTripResult(MarketTripEnd.NoMarketplace, false, 0, 1), result);
        Assert.Empty(connection.Sent);
        Assert.Null(trips.StepOf(TestPlay.Key));
    }

    [Fact]
    public async Task ARunWhosePricesAreTooOldReadsThemAllFirstComesBackAndPassesItsFirstRune()
    {
        await using var play = new TestPlay();
        var (connection, bot) = await TestRuneTrip.InTheWorkshopAsync(play, bought: 10);
        var activity = Activity(play, Prices(play.Time.GetUtcNow().AddHours(-13)));
        var run = bot.StartActivity(activity);
        var trip = new TestRuneTrip(play, connection);

        await trip.LeaveTheWorkshopAsync(bought: 10);
        Assert.True(activity.Session.Trip is { Buys: false });

        await trip.ToTheMarketplaceAsync();
        await trip.ReadAsync(new Dictionary<int, long>(), TestRuneTrip.AmuletRunes);
        await trip.BackAsync(bought: 10);

        // Back in the workshop with the amulet: the first rune, and no second trip for the prices nobody listed.
        Assert.Equal(TestRuneTrip.BoughtUid, Assert.IsType<ExchangeObjectUseInWorkshopRequest>(await trip.NextAsync()).Uid);
        connection.Server(new SmithmagicResultEvent { Result = SmithmagicResult.Success, Details = new SmithmagicDetails { Item = TestRuneTrip.Amulet(20, 20), MagicPool = 0 } });

        Assert.Equal(ActivityOutcome.Done, await TestWalks.AdvanceUntilDoneAsync(play.Time, run.Completion));
        Assert.Equal((1, SmithmagicEnd.Done), (activity.Runes, activity.Session.End));
        Assert.Null(activity.Session.Trip);
    }

    [Fact]
    public async Task ARunWhoseUsableRunesPricesAreFreshPassesItsFirstRuneAtOnceThoughTheRunesItNeverPicksHaveNone()
    {
        // As on 2026-12-03, the Ra runes and the movement's never listed, so never priced: each start went to the marketplace
        // for them. Only the runes DofusFM may pick count (D637).
        await using var play = new TestPlay();
        var (connection, bot) = await TestRuneTrip.InTheWorkshopAsync(play, bought: 10);
        var run = bot.StartActivity(Activity(play, Prices(play.Time.GetUtcNow().AddHours(-11))));

        Assert.Equal(TestRuneTrip.BoughtUid, Assert.IsType<ExchangeObjectUseInWorkshopRequest>(await TestWalks.SentAsync(play, connection, 1)).Uid);

        run.Stop();
        connection.Server(new SmithmagicResultEvent { Result = SmithmagicResult.Failure, Details = new SmithmagicDetails { Item = TestRuneTrip.Amulet(16, 20), MagicPool = 0 } });
        Assert.Equal(ActivityOutcome.Stopped, await TestWalks.AdvanceUntilDoneAsync(play.Time, run.Completion));
        Assert.Single(connection.Sent);
    }

    [Fact]
    public async Task ARefreshAskedWhileARuneIsInFlightIsMadeOnceItsResultCameThenTheRunGoesOn()
    {
        await using var play = new TestPlay();
        var (connection, bot) = await TestRuneTrip.InTheWorkshopAsync(play, bought: 10);
        var activity = Activity(play, Prices(play.Time.GetUtcNow()));
        var run = bot.StartActivity(activity);
        var trip = new TestRuneTrip(play, connection);

        Assert.IsType<ExchangeObjectUseInWorkshopRequest>(await trip.NextAsync());

        // Asked with the rune in flight: its result comes first, then the trip.
        activity.RefreshPrices([TestPlay.VitalityRuneId, TestPlay.ChanceRuneId, TestPlay.VitalityRuneId]);
        Assert.True(activity.IsRefreshAsked);
        connection.Server(new SmithmagicResultEvent { Result = SmithmagicResult.Failure, Details = new SmithmagicDetails { Item = TestRuneTrip.Amulet(16, 20), MagicPool = 0 } });

        await trip.LeaveTheWorkshopAsync(bought: 9);
        Assert.Equal(1, activity.Runes);
        await trip.ToTheMarketplaceAsync();
        await trip.ReadAsync(new Dictionary<int, long> { [TestPlay.ChanceRuneId] = 90 }, TestPlay.VitalityRuneId, TestPlay.ChanceRuneId);
        await trip.BackAsync(bought: 9);

        Assert.False(activity.IsRefreshAsked);
        Assert.Equal(TestRuneTrip.BoughtUid, Assert.IsType<ExchangeObjectUseInWorkshopRequest>(await trip.NextAsync()).Uid);
        connection.Server(new SmithmagicResultEvent { Result = SmithmagicResult.Success, Details = new SmithmagicDetails { Item = TestRuneTrip.Amulet(20, 20), MagicPool = 0 } });

        Assert.Equal(ActivityOutcome.Done, await TestWalks.AdvanceUntilDoneAsync(play.Time, run.Completion));
        Assert.Equal(2, activity.Runes);
    }

    [Fact]
    public async Task TheMarketplaceClosingWhileThePricesAreReadEndsTheRunAwaySayingWhyNeverTryingAgain()
    {
        await using var play = new TestPlay();
        var (connection, bot) = await TestRuneTrip.InTheWorkshopAsync(play, bought: 10);
        var activity = Activity(play, new TestItemPrices());
        var run = bot.StartActivity(activity);
        var trip = new TestRuneTrip(play, connection);

        await trip.LeaveTheWorkshopAsync(bought: 10);
        await trip.ToTheMarketplaceAsync();
        Assert.Equal(new MarketItemPricesRequest { ItemId = TestPlay.VitalityRuneId, Follow = true }, await trip.NextAsync());
        connection.Server(new ExchangeLeaveEvent());

        Assert.Equal(ActivityOutcome.Failed, await TestWalks.AdvanceUntilDoneAsync(play.Time, run.Completion));

        var sent = connection.Sent.Count;

        play.Time.Advance(TimeSpan.FromMinutes(1));
        await bot.ProcessedAsync();

        Assert.Equal(sent, connection.Sent.Count);
        Assert.True(Assert.IsType<ActivityException>(run.Failure).IsFinal);
        Assert.Equal((SmithmagicEnd.Prices, (MarketTripEnd?)MarketTripEnd.Closed), (activity.Session.End, activity.Session.PricesEnd));
        Assert.Equal("Stopped after {0} runes: the marketplace closed while reading the prices; the item is in the bags", activity.Report!.Ended!.Format.In(System.Globalization.CultureInfo.InvariantCulture));
        Assert.Equal(TestPlay.EastMapId, bot.State.MapId);
        Assert.True(bot.State.Inventory.ContainsKey(TestRuneTrip.AmuletUid));
    }
}
