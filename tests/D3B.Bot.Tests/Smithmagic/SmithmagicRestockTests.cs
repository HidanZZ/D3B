using System.Collections.Immutable;
using System.Globalization;
using D3B.Bot.Activities;
using D3B.Bot.Journal;
using D3B.Bot.Market;
using D3B.Bot.Runtime;
using D3B.Bot.Smithmagic;
using D3B.Bot.Tests.Movement;
using D3B.Bot.Tests.Runtime;
using D3B.Data.Tests;
using D3B.Protocol.Game;

namespace D3B.Bot.Tests.Smithmagic;

/// <summary>A run lacking a rune: its line left as it is, or, its setup restocking, out to the runes' marketplace once, one lot of each rune DofusFM may pick that is out bought, no other price read, and back (D607, D608, D609, D623, D626).</summary>
public sealed class SmithmagicRestockTests : IDisposable
{
    private const int AmuletUid = TestRuneTrip.AmuletUid;
    private const int BoughtUid = TestRuneTrip.BoughtUid;
    private const long Carried = TestRuneTrip.Carried;

    private readonly TemporaryDirectory _directory = new();

    public void Dispose()
    {
        _directory.Dispose();
    }

    // The amulet's vitality and chance raised to 20, its movement line read in at 0: the bags hold no Pa Vi, Ra Cha nor Mv, of
    // which DofusFM may pick the Pa Vi only.
    // The prices refreshed before a run are the price trip's tests: these runs start with the prices they have, unless told.
    private static SmithmagicSetup Setup(RestockSetup restock, bool onlyVitality = false, bool refreshPrices = false)
    {
        return new SmithmagicSetup
        {
            ItemId = TestPlay.AmuletId,
            Lines = onlyVitality
                ? [new() { Characteristic = 11, Floor = 20 }, new() { Characteristic = 13, Floor = 20, Ignored = true }, new() { Characteristic = 23, Ignored = true }]
                : [new() { Characteristic = 11, Floor = 20 }, new() { Characteristic = 13, Floor = 20 }],
            Restock = restock,
            RefreshPrices = refreshPrices,
        };
    }

    private static MarketItemPricesEvent Listed(params long[] prices)
    {
        return TestRuneTrip.Listed(TestPlay.PaVitalityRuneId, prices);
    }

    private static TestItemPrices Known(long price, DateTimeOffset? seenAt = null)
    {
        var prices = new TestItemPrices();

        foreach (var rune in TestRuneTrip.AmuletRunes)
            prices.Set(rune, price, seenAt);

        return prices;
    }

    private static ImmutableSortedDictionary<int, int> Lots(params (int Rune, int Lot)[] lots)
    {
        return lots.ToImmutableSortedDictionary(lot => lot.Rune, lot => lot.Lot);
    }

    private SmithmagicActivity Activity(TestPlay play, SmithmagicSetup setup, TestItemPrices? prices = null)
    {
        var setups = new SmithmagicSetups(_directory.Combine(Guid.NewGuid().ToString("N")));

        setups.Save(setup);

        return new SmithmagicActivity(play.Tables, setups, prices);
    }

    private static async Task PassFirstRuneAsync(TestRuneTrip trip, TestConnection connection)
    {
        Assert.Equal(BoughtUid, Assert.IsType<ExchangeObjectUseInWorkshopRequest>(await trip.NextAsync()).Uid);
        connection.Server(new SmithmagicResultEvent { Result = SmithmagicResult.Success, Details = new SmithmagicDetails { Item = TestRuneTrip.Amulet(20, 20), MagicPool = 0 } });
    }

    [Fact]
    public async Task ARuneLackingStopsTheRunWhenItsSetupDoesNotRestockNamingTheRuneAndTheLine()
    {
        await using var play = new TestPlay();
        var (connection, bot) = await TestRuneTrip.InTheWorkshopAsync(play);
        var activity = Activity(play, Setup(new RestockSetup()));
        var run = bot.StartActivity(activity);

        // As on 2026-12-04, the last Rune Po passed: the run stops on the vitality's Pa Vi out, saying so in words the player
        // acts on, in the run's status, its summary and the journal's line for its end (D625).
        Assert.Equal(ActivityOutcome.Failed, await TestWalks.AdvanceUntilDoneAsync(play.Time, run.Completion));

        var reason = Assert.IsType<ActivityException>(run.Failure).Reason!;

        Assert.Empty(connection.Sent);
        Assert.Equal("Plus de {0} pour la ligne {1} : réapprovisionne-la à la main puis relance.", reason.Format.In(CultureInfo.GetCultureInfo("fr")));
        Assert.Equal([TestPlay.PaVitalityRuneId, 11L], reason.Values.Select(value => value.Id));
        Assert.Equal((reason, reason), (activity.Report!.Doing, activity.Report.Ended));
        Assert.Equal((SmithmagicEnd.RuneOut, (int?)11), (activity.Session.End, activity.Session.EndCharacteristic));
        Assert.Contains(bot.Journal.All().OfType<ActivityOverEntry>(), over => over.Error == run.Failure!.Message);
        Assert.NotNull(bot.State.Workshop?.Item);
    }

    [Fact]
    public async Task AnExosRuneLackingStopsTheRunWhenItsSetupDoesNotRestockNamingTheExosLine()
    {
        await using var play = new TestPlay();
        var (connection, bot) = await TestRuneTrip.InTheWorkshopAsync(play);
        var setup = Setup(new RestockSetup()) with { Run = SmithmagicRun.Exo, Exo = ExoTarget.ActionPoints, Lines = [new() { Characteristic = 11, Ignored = true }, new() { Characteristic = 13, Floor = 20 }] };
        var activity = Activity(play, setup);
        var run = bot.StartActivity(activity);

        // The lines at their targets, no Rune Ga Pa at hand: the run stops on the exo's line.
        Assert.Equal(ActivityOutcome.Failed, await TestWalks.AdvanceUntilDoneAsync(play.Time, run.Completion));
        Assert.Empty(connection.Sent);
        Assert.Equal([TestPlay.ActionRuneId, 1L], Assert.IsType<ActivityException>(run.Failure).Reason!.Values.Select(value => value.Id));
        Assert.Equal(SmithmagicEnd.RuneOut, activity.Session.End);
    }

    [Fact]
    public async Task ARuneTheBagsStillHoldOneOfIsPassedWithNoTrip()
    {
        await using var play = new TestPlay();
        var (connection, bot) = await TestRuneTrip.InTheWorkshopAsync(play, bought: 1);
        var run = bot.StartActivity(Activity(play, Setup(new RestockSetup { Enabled = true }), Known(1_000)));
        var trip = new TestRuneTrip(play, connection);

        await PassFirstRuneAsync(trip, connection);

        Assert.Equal(ActivityOutcome.Done, await TestWalks.AdvanceUntilDoneAsync(play.Time, run.Completion));
        Assert.Single(connection.Sent);
    }

    [Fact]
    public async Task OneTripBuysOnlyTheRunesDofusFmMayPickThatAreOutListsNoOtherAndComesBackOnce()
    {
        await using var play = new TestPlay();
        var (connection, bot) = await TestRuneTrip.InTheWorkshopAsync(play);

        // Known at 1,000 a rune: the automatic cap is 1,200. The Pa Vi by 100; the Ra Cha's lot of 1 is set, but a Ra Cha would
        // always take chance past 20, and the movement's target is 0: neither is bought, though both are out (D623).
        var restock = new RestockSetup { Enabled = true, Lots = Lots((TestPlay.PaVitalityRuneId, 100), (TestPlay.RaChanceRuneId, 1)) };
        var activity = Activity(play, Setup(restock), Known(1_000));
        var run = bot.StartActivity(activity);
        var trip = new TestRuneTrip(play, connection);

        await trip.LeaveTheWorkshopAsync();
        Assert.True(activity.Session.Trip is { Buys: true, Phase: MarketTripPhase.Leaving or MarketTripPhase.Travelling });
        await trip.ToTheMarketplaceAsync();
        await trip.BuyAsync(Listed(1_100, 10_500, 50_000, 0), TestRuneTrip.Added(BoughtUid, TestPlay.PaVitalityRuneId, 100), Carried - 50_000, lot: 100);

        // Then straight back: the runes the bags still hold are not listed (D626). Measured on the owner's capture of
        // 4 December 2026, the Padgref ring's restock bought one rune, then read the prices of 18 others.
        await trip.BackAsync(bought: 100);
        await PassFirstRuneAsync(trip, connection);

        Assert.Equal(ActivityOutcome.Done, await TestWalks.AdvanceUntilDoneAsync(play.Time, run.Completion));

        var session = activity.Session;

        Assert.Equal([(TestPlay.PaVitalityRuneId, 100, 50_000L)], session.Purchases.Select(purchase => (purchase.Rune, purchase.Quantity, purchase.Paid)));
        Assert.Equal([(100, 50_000L)], connection.Sent.OfType<MarketBuyRequest>().Select(buy => (buy.Quantity, buy.Price)));
        Assert.Equal([TestPlay.PaVitalityRuneId], connection.Sent.OfType<MarketItemPricesRequest>().Select(asked => asked.ItemId).Distinct());
        Assert.Single(connection.Sent.OfType<InteractiveUseRequest>(), use => use.SkillInstanceId == TestPlay.MarketplaceInstanceId);
        Assert.Single(connection.Sent.OfType<MapChangeRequest>());
        Assert.Equal((50_000L, SmithmagicEnd.Done), (session.KamasBought, session.End));
        Assert.Null(session.Trip);
    }

    [Fact]
    public async Task TheSameTripTopsUpEachUsableRuneUnderAQuarterOfItsLotNotTheOthersAndNotesThem()
    {
        await using var play = new TestPlay();
        var (connection, bot) = await TestRuneTrip.InTheWorkshopAsync(play);

        // The bags hold 10 of each rune but the Pa Vi. The Vi bought by a hundred: 10 is under 25 of its lot, topped up. The Cha
        // and the Pa Cha by 10: 10 is above 2.5, neither bought nor listed (D630).
        var restock = new RestockSetup { Enabled = true, Lots = Lots((TestPlay.PaVitalityRuneId, 100), (TestPlay.VitalityRuneId, 100)) };
        var activity = Activity(play, Setup(restock), Known(1_000));
        var run = bot.StartActivity(activity);
        var trip = new TestRuneTrip(play, connection);

        await trip.LeaveTheWorkshopAsync();
        await trip.ToTheMarketplaceAsync();
        await trip.BuyAsync(Listed(1_100, 10_500, 50_000, 0), TestRuneTrip.Added(BoughtUid, TestPlay.PaVitalityRuneId, 100), Carried - 50_000, lot: 100);
        await trip.BuyAsync(TestRuneTrip.Listed(TestPlay.VitalityRuneId, 400, 3_500, 30_000, 0), TestRuneTrip.Added(BoughtUid + 1, TestPlay.VitalityRuneId, 100), Carried - 80_000, lot: 100);
        await trip.BackAsync(bought: 100);
        await PassFirstRuneAsync(trip, connection);

        Assert.Equal(ActivityOutcome.Done, await TestWalks.AdvanceUntilDoneAsync(play.Time, run.Completion));
        Assert.Equal([(TestPlay.VitalityRuneId, 100, 30_000L), (TestPlay.PaVitalityRuneId, 100, 50_000L)], activity.Session.Purchases.Select(purchase => (purchase.Rune, purchase.Quantity, purchase.Paid)).Order());
        Assert.Equal([TestPlay.PaVitalityRuneId, TestPlay.VitalityRuneId], connection.Sent.OfType<MarketItemPricesRequest>().Select(asked => asked.ItemId).Distinct());
        Assert.Single(connection.Sent.OfType<InteractiveUseRequest>(), use => use.SkillInstanceId == TestPlay.MarketplaceInstanceId);
        Assert.Contains(TestPlay.VitalityRuneId.ToString(CultureInfo.InvariantCulture), Assert.Single(bot.Journal.All().OfType<NoteEntry>()).Text);
    }

    [Fact]
    public async Task TheMarketplaceIsLeftOnlyOnceTheClientHadItsDisplayTimeAfterItsLastAnswer()
    {
        await using var play = new TestPlay();
        var (connection, bot) = await TestRuneTrip.InTheWorkshopAsync(play);
        var run = bot.StartActivity(Activity(play, Setup(new RestockSetup { Enabled = true }, onlyVitality: true), Known(1_000)));
        var trip = new TestRuneTrip(play, connection);

        await trip.LeaveTheWorkshopAsync();
        await trip.ToTheMarketplaceAsync();
        await trip.BuyAsync(Listed(1_100, 10_500, 0, 0), TestRuneTrip.Added(BoughtUid, TestPlay.PaVitalityRuneId, 10), Carried - 10_500);

        // Measured on the owner's captures of 3 and 4 December 2026: left in the millisecond the last item stopped being
        // followed, the marketplace stayed on the client's screen, and the workshop opened over it (D626).
        var unfollowed = play.Time.GetUtcNow();

        Assert.Equal(new DialogLeaveRequest(), await trip.NextAsync());
        Assert.True(play.Time.GetUtcNow() - unfollowed >= BotDelays.Measured.Display);
        Assert.False(run.IsOver);
    }

    [Fact]
    public async Task ALotOfAHundredIsOneRequestForAHundredAtTheHundredsPriceNeverSmallerLotsEvenWhenCheaperByTheOne()
    {
        await using var play = new TestPlay();
        var (connection, bot) = await TestRuneTrip.InTheWorkshopAsync(play);

        // As the bot's capture of 2026-11-30 listed one: 143 by the one, 1,783 by ten, 16,779 by a hundred.
        var activity = Activity(play, Setup(new RestockSetup { Enabled = true, Lots = Lots((TestPlay.PaVitalityRuneId, 100)) }, onlyVitality: true), Known(170));
        var run = bot.StartActivity(activity);
        var trip = new TestRuneTrip(play, connection);

        await trip.LeaveTheWorkshopAsync();
        await trip.ToTheMarketplaceAsync();
        await trip.BuyAsync(Listed(143, 1_783, 16_779, 163_997), TestRuneTrip.Added(BoughtUid, TestPlay.PaVitalityRuneId, 100), Carried - 16_779, lot: 100);
        Assert.Equal(100, bot.State.Inventory[BoughtUid].Quantity);

        await trip.BackAsync(bought: 100);
        await PassFirstRuneAsync(trip, connection);

        Assert.Equal(ActivityOutcome.Done, await TestWalks.AdvanceUntilDoneAsync(play.Time, run.Completion));
        Assert.Equal(new MarketBuyRequest { Quantity = 100, Uid = TestRuneTrip.OfferUid, Price = 16_779 }, Assert.Single(connection.Sent.OfType<MarketBuyRequest>()));
        Assert.Equal((100, 16_779L), (activity.Session.Purchases.Single().Quantity, activity.Session.KamasBought));
    }

    [Fact]
    public async Task ARuneOfNoPriceEverKnownIsCappedByThePriceOfItsLotListedThereAndBoughtOnTheSameTrip()
    {
        await using var play = new TestPlay();
        var (connection, bot) = await TestRuneTrip.InTheWorkshopAsync(play);
        var activity = Activity(play, Setup(new RestockSetup { Enabled = true }, onlyVitality: true), new TestItemPrices());
        var run = bot.StartActivity(activity);
        var trip = new TestRuneTrip(play, connection);

        await trip.LeaveTheWorkshopAsync();
        await trip.ToTheMarketplaceAsync();

        // Listed first, 10,500 the ten: a cap of 1,260 a rune; listed again, still 10,500, then bought.
        Assert.Equal(new MarketItemPricesRequest { ItemId = TestPlay.PaVitalityRuneId, Follow = true }, await trip.NextAsync());
        connection.Server(Listed(1_100, 10_500, 0, 0));
        Assert.Equal(new MarketItemPricesRequest { ItemId = TestPlay.PaVitalityRuneId }, await trip.NextAsync());
        await trip.BuyAsync(Listed(1_100, 10_500, 0, 0), TestRuneTrip.Added(BoughtUid, TestPlay.PaVitalityRuneId, 10), Carried - 10_500);
        await trip.BackAsync(bought: 10);
        await PassFirstRuneAsync(trip, connection);

        Assert.Equal(ActivityOutcome.Done, await TestWalks.AdvanceUntilDoneAsync(play.Time, run.Completion));
        Assert.Equal(10_500L, activity.Session.KamasBought);
    }

    [Fact]
    public async Task APriceKnownBeforeTheTripCapsTheRuneAndOneListedAboveItIsNotBoughtTheRunEndingBackInTheWorkshop()
    {
        await using var play = new TestPlay();
        var (connection, bot) = await TestRuneTrip.InTheWorkshopAsync(play);
        var activity = Activity(play, Setup(new RestockSetup { Enabled = true }, onlyVitality: true), Known(1_000));
        var run = bot.StartActivity(activity);
        var trip = new TestRuneTrip(play, connection);

        await trip.LeaveTheWorkshopAsync();
        await trip.ToTheMarketplaceAsync();

        // 1,500 a rune now, above the cap of 1,200 the price known before allows: nothing bought.
        Assert.Equal(new MarketItemPricesRequest { ItemId = TestPlay.PaVitalityRuneId, Follow = true }, await trip.NextAsync());
        connection.Server(Listed(1_500, 15_000, 0, 0));
        Assert.Equal(new MarketItemPricesRequest { ItemId = TestPlay.PaVitalityRuneId }, await trip.NextAsync());
        await trip.BackAsync();

        Assert.Equal(ActivityOutcome.Stopped, await TestWalks.AdvanceUntilDoneAsync(play.Time, run.Completion));
        Assert.DoesNotContain(connection.Sent, request => request is MarketBuyRequest);
        Assert.Equal((SmithmagicEnd.Restock, (RestockEnd?)RestockEnd.TooExpensive), (activity.Session.End, activity.Session.RestockEnd));
        Assert.Equal("Stopped after {0} runes: {1} costs more than its cap", activity.Report!.Ended!.Format.In(CultureInfo.InvariantCulture));
        Assert.Equal(AmuletUid, bot.State.Workshop?.Item?.InstanceId);
    }

    [Fact]
    public async Task ARuneLackingWithNoCapSetByHandIsNotWorthTheTrip()
    {
        await using var play = new TestPlay();
        var (connection, bot) = await TestRuneTrip.InTheWorkshopAsync(play);
        var activity = Activity(play, Setup(new RestockSetup { Enabled = true, Price = RestockPrice.Fixed }), Known(1_000));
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

        // 10,000 to spend: the Pa Vi's lot of 10,500 cannot be paid with it.
        var activity = Activity(play, Setup(new RestockSetup { Enabled = true, SpendLimit = 10_000 }), Known(1_000));
        var run = bot.StartActivity(activity);
        var trip = new TestRuneTrip(play, connection);

        await trip.LeaveTheWorkshopAsync();
        await trip.ToTheMarketplaceAsync();

        Assert.Equal(new MarketItemPricesRequest { ItemId = TestPlay.PaVitalityRuneId, Follow = true }, await trip.NextAsync());
        connection.Server(Listed(1_100, 10_500, 0, 0));
        Assert.Equal(new MarketItemPricesRequest { ItemId = TestPlay.PaVitalityRuneId }, await trip.NextAsync());
        await trip.BackAsync();

        Assert.Equal(ActivityOutcome.Stopped, await TestWalks.AdvanceUntilDoneAsync(play.Time, run.Completion));
        Assert.DoesNotContain(connection.Sent, request => request is MarketBuyRequest);
        Assert.Equal((RestockEnd.SpendLimit, 0L), (activity.Session.RestockEnd!.Value, activity.Session.KamasBought));
        Assert.Equal([0L, TestPlay.PaVitalityRuneId, 0], activity.Report!.Ended!.Values.Select(value => value.Id));
    }

    [Fact]
    public async Task PricesTooOldAtTheStartAreReadOnTheRestocksOwnTripNotOnOneBefore()
    {
        await using var play = new TestPlay();
        var (connection, bot) = await TestRuneTrip.InTheWorkshopAsync(play);
        var activity = Activity(play, Setup(new RestockSetup { Enabled = true }, onlyVitality: true, refreshPrices: true), Known(1_000, play.Time.GetUtcNow().AddHours(-13)));
        var run = bot.StartActivity(activity);
        var trip = new TestRuneTrip(play, connection);

        // Straight to the purchases: the first trip is the restock's, which reads the old prices too.
        await trip.LeaveTheWorkshopAsync();
        Assert.True(activity.Session.Trip is { Buys: true });
        await trip.ToTheMarketplaceAsync();
        await trip.BuyAsync(Listed(1_100, 10_500, 0, 0), TestRuneTrip.Added(BoughtUid, TestPlay.PaVitalityRuneId, 10), Carried - 10_500);
        await trip.ReadAsync(new Dictionary<int, long>(), TestPlay.VitalityRuneId);
        await trip.BackAsync(bought: 10);
        await PassFirstRuneAsync(trip, connection);

        Assert.Equal(ActivityOutcome.Done, await TestWalks.AdvanceUntilDoneAsync(play.Time, run.Completion));
        Assert.Single(connection.Sent.OfType<InteractiveUseRequest>(), use => use.SkillInstanceId == TestPlay.MarketplaceInstanceId);
    }

    [Fact]
    public async Task TheMarketplaceClosingDuringAPurchaseEndsTheRunWhereItStands()
    {
        await using var play = new TestPlay();
        var (connection, bot) = await TestRuneTrip.InTheWorkshopAsync(play);
        var activity = Activity(play, Setup(new RestockSetup { Enabled = true }), Known(1_000));
        var run = bot.StartActivity(activity);
        var trip = new TestRuneTrip(play, connection);

        await trip.LeaveTheWorkshopAsync();
        await trip.ToTheMarketplaceAsync();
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
