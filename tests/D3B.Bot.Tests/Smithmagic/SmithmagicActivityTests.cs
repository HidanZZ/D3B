using System.Globalization;
using D3B.Bot.Activities;
using D3B.Bot.Characters;
using D3B.Bot.Runtime;
using D3B.Bot.Smithmagic;
using D3B.Bot.Tests.Movement;
using D3B.Bot.Tests.Runtime;
using D3B.Data.Tests;
using D3B.Protocol.Game;

namespace D3B.Bot.Tests.Smithmagic;

public sealed class SmithmagicActivityTests : IDisposable
{
    private const int AmuletUid = 900;
    private const int VitalityLine = 11;
    private const int ChanceLine = 13;
    private const int MovementLine = 23;
    private const int ActionLine = 1;

    // The workshop's runes, each its own stack: the bags' and, ticked, the bank's.
    private static readonly (int Uid, int ItemId)[] _runes =
    [
        (501, TestPlay.VitalityRuneId),
        (502, TestPlay.PaVitalityRuneId),
        (503, TestPlay.RaVitalityRuneId),
        (504, TestPlay.ChanceRuneId),
        (505, TestPlay.PaChanceRuneId),
        (506, TestPlay.RaChanceRuneId),
        (507, TestPlay.MovementRuneId),
        (508, TestPlay.ActionRuneId),
    ];

    private readonly TemporaryDirectory _directory = new();

    // The prices refreshed before a run are the price trip's tests (D622): these runs start with the prices they have.
    private static SmithmagicSetup Setup(SmithmagicRun run = SmithmagicRun.Standard, ExoTarget exo = ExoTarget.ActionPoints, DropStop drop = DropStop.Never, bool vitalityIgnored = false, bool chanceIgnored = false, int? maxRunes = null, long? maxKamas = null, SmithmagicPace pace = SmithmagicPace.X3, int customPause = SmithmagicSetup.DefaultCustomPause)
    {
        return new SmithmagicSetup
        {
            MaxRunes = maxRunes,
            MaxKamas = maxKamas,
            Pace = pace,
            CustomPause = customPause,
            ItemId = TestPlay.AmuletId,
            Lines = [new() { Characteristic = VitalityLine, Floor = 20, Ignored = vitalityIgnored }, new() { Characteristic = ChanceLine, Floor = 20, Ignored = chanceIgnored }],
            Run = run,
            Exo = exo,
            StopOnDrop = drop,
            RefreshPrices = false,
        };
    }

    private SmithmagicSetups Setups(SmithmagicSetup? saved = null)
    {
        var setups = new SmithmagicSetups(_directory.Combine(Guid.NewGuid().ToString("N")));

        if (saved is not null)
            setups.Save(saved);

        return setups;
    }

    public void Dispose()
    {
        _directory.Dispose();
    }

    private static ObjectItem Amulet(int vitality, int chance, int movement = 0, int action = 0, int uid = AmuletUid)
    {
        var item = new ObjectItem { Uid = uid, ItemId = TestPlay.AmuletId, Quantity = 1 };

        item.Effects.Add(new ObjectEffect { ActionId = TestPlay.VitalityEffect, Integer = vitality });
        item.Effects.Add(new ObjectEffect { ActionId = TestPlay.ChanceEffect, Integer = chance });

        if (movement > 0)
            item.Effects.Add(new ObjectEffect { ActionId = TestPlay.MovementEffect, Integer = movement });

        if (action > 0)
            item.Effects.Add(new ObjectEffect { ActionId = TestPlay.ActionEffect, Integer = action });

        return item;
    }

    private static SmithmagicResultEvent Result(SmithmagicResult result, ObjectItem item, float pool = 0)
    {
        return new SmithmagicResultEvent { Result = result, Details = new SmithmagicDetails { Item = item, MagicPool = pool, Change = SmithmagicDetails.Types.MagicPoolChange.Unchanged } };
    }

    private static ExchangeObjectUseInWorkshopRequest Use(int uid)
    {
        return new ExchangeObjectUseInWorkshopRequest { Uid = uid, Flag2 = true, Quantity = 1 };
    }

    /// <summary>The player opened the workshop and put the amulet in, as the owner's capture of 2026-11-29 orders it: the inventory whole, the workshop opened, the item put in with the magic pool.</summary>
    private static async Task<(TestConnection Connection, BotActor Bot)> InTheWorkshopAsync(TestPlay play, ObjectItem amulet)
    {
        var (connection, bot) = await play.EnterAsync(301);
        var inventory = new InventoryContentEvent();

        inventory.Objects.Add(_runes.Select(rune => new InventoryObject { Item = new ObjectItem { Uid = rune.Uid, ItemId = rune.ItemId, Quantity = 10 }, Position = InventoryItem.NotWorn }));
        connection.Server(inventory);
        connection.Server(new WorkshopStartedEvent { SkillId = 168 });

        var added = new ExchangeObjectsAddedEvent { MagicPool = 0 };

        added.Objects.Add(new InventoryObject { Item = amulet, Position = InventoryItem.NotWorn });
        connection.Server(added);
        await bot.ProcessedAsync();

        return (connection, bot);
    }

    private static string[] Texts(SmithmagicActivity activity)
    {
        return [.. activity.Report!.Counts.Select(count => count.Text.Format.In(CultureInfo.InvariantCulture))];
    }

    [Fact]
    public async Task TheWorkshopIsReadAsThePlayerFilledIt()
    {
        await using var play = new TestPlay();
        var (_, bot) = await InTheWorkshopAsync(play, Amulet(16, 20));
        var workshop = Assert.IsType<SmithmagicWorkshop>(bot.State.Workshop);

        Assert.True(bot.State.IsInDialog);
        Assert.Equal(168, workshop.SkillId);
        Assert.Equal(new ForgeEffect(TestPlay.VitalityEffect, 16), workshop.Item!.Effects[0]);
    }

    [Fact]
    public async Task ARunRaisesTheLinesOneRuneAtATimeUntilNothingIsLeftThenIsDone()
    {
        await using var play = new TestPlay();
        var (connection, bot) = await InTheWorkshopAsync(play, Amulet(16, 20));
        var activity = new SmithmagicActivity(play.Tables, Setups(Setup()));
        var run = bot.StartActivity(activity);

        // Vitality 16 of 20, below its floor: DofusFM's Pa Vi, as the earlier tool chose it.
        Assert.Equal(Use(502), await TestWalks.SentAsync(play, connection, 1));
        connection.Server(Result(SmithmagicResult.Success, Amulet(20, 20)));
        connection.Server(new ObjectQuantityEvent { Object = new ObjectQuantity { Uid = 502, Quantity = 9 } });

        Assert.Equal(ActivityOutcome.Done, await TestWalks.AdvanceUntilDoneAsync(play.Time, run.Completion));
        await bot.ProcessedAsync();
        Assert.Single(connection.Sent);
        Assert.Equal(1, activity.Runes);
        Assert.Equal(9, bot.State.Inventory[502].Quantity);
        Assert.Equal(["Runes {0}", "SC {0}", "SN {0}", "EC {0}", "Reliquat {0}"], Texts(activity));
        Assert.Equal([1, 1, 0, 0, 0], activity.Report!.Counts.Select(count => (int)count.Text.Values[0].Id));
        Assert.Equal("Done after {0} runes: no rune is left to pass", activity.Report.Ended!.Format.In(CultureInfo.InvariantCulture));
        Assert.Equal([(20, (int?)20), (20, 20), (0, null)], activity.Report.Lines.Select(line => (line.Value, line.Goal)));
    }

    [Fact]
    public async Task AProfileStartedBeforeTheWorkshopOpensWaitsWithNoRuneThenForgesTheItemPutIn()
    {
        await using var play = new TestPlay();
        var (connection, bot) = await play.EnterAsync(301);
        var activity = new SmithmagicActivity(play.Tables, Setups(Setup()));
        var run = bot.StartActivity(activity);

        await Polling.UntilAsync(() => activity.Report is not null);
        play.Time.Advance(TimeSpan.FromSeconds(10));
        await bot.ProcessedAsync();

        Assert.False(run.IsOver);
        Assert.Empty(connection.Sent);
        Assert.Equal("Waiting for a smithmagic workshop with an item in it", activity.Report!.Doing.Format.In(CultureInfo.InvariantCulture));

        var inventory = new InventoryContentEvent();

        inventory.Objects.Add(_runes.Select(rune => new InventoryObject { Item = new ObjectItem { Uid = rune.Uid, ItemId = rune.ItemId, Quantity = 10 }, Position = InventoryItem.NotWorn }));
        connection.Server(inventory);
        connection.Server(new WorkshopStartedEvent { SkillId = 168 });

        var added = new ExchangeObjectsAddedEvent { MagicPool = 0 };

        added.Objects.Add(new InventoryObject { Item = Amulet(16, 20), Position = InventoryItem.NotWorn });
        connection.Server(added);

        Assert.Equal(Use(502), await TestWalks.SentAsync(play, connection, 1));
        connection.Server(Result(SmithmagicResult.Success, Amulet(20, 20)));
        Assert.Equal(ActivityOutcome.Done, await TestWalks.AdvanceUntilDoneAsync(play.Time, run.Completion));

        var recent = Assert.Single(activity.Report!.Recent);

        Assert.Equal([TestPlay.PaVitalityRuneId, VitalityLine, 16, 20], recent.Text.Values.Select(value => (int)value.Id));
        Assert.True(recent.Landed);
    }

    [Fact]
    public async Task AnItemWithNoSetupSavedSpendsNoRuneThenRunsOnceItIsSaved()
    {
        await using var play = new TestPlay();
        var (connection, bot) = await InTheWorkshopAsync(play, Amulet(16, 20));
        var setups = Setups();
        var activity = new SmithmagicActivity(play.Tables, setups);
        var run = bot.StartActivity(activity);

        await Polling.UntilAsync(() => activity.Report is not null);
        play.Time.Advance(TimeSpan.FromSeconds(10));
        await bot.ProcessedAsync();

        Assert.Empty(connection.Sent);
        Assert.False(run.IsOver);
        Assert.Equal("Waiting for {0}'s setup: save it in the character's tab", activity.Report!.Doing.Format.In(CultureInfo.InvariantCulture));
        Assert.Empty(activity.Report.Lines);

        setups.Save(Setup());
        play.Time.Advance(TimeSpan.FromSeconds(3));

        Assert.Equal(Use(502), await TestWalks.SentAsync(play, connection, 1));
        run.Stop();
        connection.Server(Result(SmithmagicResult.Success, Amulet(20, 20)));
        Assert.Equal(ActivityOutcome.Stopped, await TestWalks.AdvanceUntilDoneAsync(play.Time, run.Completion));
    }

    [Fact]
    public async Task AnotherItemPutInTheWorkshopIsForgedWithTheSetupOfItsKind()
    {
        await using var play = new TestPlay();
        var (connection, bot) = await InTheWorkshopAsync(play, Amulet(16, 20));
        var activity = new SmithmagicActivity(play.Tables, Setups(Setup()));

        // Half a second between two runes, as by default, so that the player takes the item out between them.
        play.Bots.Delays = play.Bots.Delays with { BetweenSteps = TimeSpan.FromMilliseconds(500) };

        var run = bot.StartActivity(activity);

        Assert.Equal(Use(502), await TestWalks.SentAsync(play, connection, 1));
        connection.Server(Result(SmithmagicResult.Failure, Amulet(16, 20)));
        await bot.ProcessedAsync();
        play.Time.Advance(TimeSpan.FromMilliseconds(500));
        Assert.Equal(Use(502), await TestWalks.SentAsync(play, connection, 2));

        // The rune in flight is the first amulet's; then the player takes it out and puts a second in, between two runes.
        connection.Server(Result(SmithmagicResult.Failure, Amulet(16, 20)));
        await bot.ProcessedAsync();
        connection.Server(new ExchangeObjectRemovedEvent { Uid = AmuletUid });

        var second = new ExchangeObjectsAddedEvent { MagicPool = 0 };

        second.Objects.Add(new InventoryObject { Item = Amulet(17, 20, uid: AmuletUid + 1), Position = InventoryItem.NotWorn });
        connection.Server(second);
        await bot.ProcessedAsync();
        play.Time.Advance(TimeSpan.FromMilliseconds(500));

        Assert.Equal(Use(502), await TestWalks.SentAsync(play, connection, 3));
        Assert.Equal(AmuletUid + 1, bot.State.Workshop!.Item!.InstanceId);
        connection.Server(Result(SmithmagicResult.Success, Amulet(20, 20, uid: AmuletUid + 1)));

        Assert.Equal(ActivityOutcome.Done, await TestWalks.AdvanceUntilDoneAsync(play.Time, run.Completion));
        Assert.Equal(3, activity.Runes);
    }

    [Fact]
    public async Task ASetupSavedWhileARuneIsInFlightAppliesFromTheNextRune()
    {
        await using var play = new TestPlay();
        var (connection, bot) = await InTheWorkshopAsync(play, Amulet(16, 19));
        var setups = Setups(Setup(chanceIgnored: true));
        var run = bot.StartActivity(new SmithmagicActivity(play.Tables, setups));

        // Chance ignored: vitality's Pa Vi first; then vitality ignored, chance wanted, saved before the result.
        Assert.Equal(Use(502), await TestWalks.SentAsync(play, connection, 1));
        setups.Save(Setup(vitalityIgnored: true));
        connection.Server(Result(SmithmagicResult.Success, Amulet(20, 19)));

        Assert.Equal(Use(505), await TestWalks.SentAsync(play, connection, 2));
        run.Stop();
        connection.Server(Result(SmithmagicResult.Failure, Amulet(20, 19)));
        Assert.Equal(ActivityOutcome.Stopped, await TestWalks.AdvanceUntilDoneAsync(play.Time, run.Completion));
    }

    [Fact]
    public async Task AResultForAnotherItemPausesFailClosed()
    {
        await using var play = new TestPlay();
        var (connection, bot) = await InTheWorkshopAsync(play, Amulet(16, 20));
        var run = bot.StartActivity(new SmithmagicActivity(play.Tables, Setups(Setup())));

        Assert.Equal(Use(502), await TestWalks.SentAsync(play, connection, 1));
        connection.Server(Result(SmithmagicResult.Success, Amulet(20, 20, uid: AmuletUid + 1)));

        Assert.Equal(ActivityOutcome.Failed, await TestWalks.AdvanceUntilDoneAsync(play.Time, run.Completion));
        Assert.Single(connection.Sent);

        var failure = Assert.IsType<ActivityException>(run.Failure);

        Assert.True(failure.IsFinal);
        Assert.Contains("changed while a rune was applied", failure.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AStopAskedWhileARuneIsInFlightWaitsForItsResultThenStopsBeforeTheNext()
    {
        await using var play = new TestPlay();
        var (connection, bot) = await InTheWorkshopAsync(play, Amulet(16, 20));
        var activity = new SmithmagicActivity(play.Tables, Setups(Setup()));
        var run = bot.StartActivity(activity);

        Assert.Equal(Use(502), await TestWalks.SentAsync(play, connection, 1));
        run.Stop();
        await bot.ProcessedAsync();
        Assert.False(run.IsOver);

        // Vitality still below its floor: a run not stopped would pass another rune.
        connection.Server(Result(SmithmagicResult.Failure, Amulet(16, 19)));

        Assert.Equal(ActivityOutcome.Stopped, await TestWalks.AdvanceUntilDoneAsync(play.Time, run.Completion));
        Assert.Single(connection.Sent);
        Assert.Equal(1, activity.Runes);
        Assert.Equal(1, (int)activity.Report!.Counts[3].Text.Values[0].Id);
    }

    [Fact]
    public async Task AWatchedLineGoingDownStopsAStandardRun()
    {
        await using var play = new TestPlay();
        var (connection, bot) = await InTheWorkshopAsync(play, Amulet(16, 20, movement: 1));
        var activity = new SmithmagicActivity(play.Tables, Setups(Setup(drop: DropStop.MovementPoints)));
        var run = bot.StartActivity(activity);

        Assert.Equal(Use(502), await TestWalks.SentAsync(play, connection, 1));
        connection.Server(Result(SmithmagicResult.Success, Amulet(20, 20, movement: 0)));

        Assert.Equal(ActivityOutcome.Stopped, await TestWalks.AdvanceUntilDoneAsync(play.Time, run.Completion));
        Assert.Single(connection.Sent);
        Assert.Equal("Stopped after {1} runes: {0} dropped", activity.Report!.Ended!.Format.In(CultureInfo.InvariantCulture));
        Assert.Equal(MovementLine, activity.Report.Ended.Values[0].Id);
        Assert.Equal(1, (int)activity.Report.Counts[2].Text.Values[0].Id);
    }

    [Fact]
    public async Task AnExoRunPassesItsRuneOnceTheLinesAreRaisedAndIsDoneOnceTheLineIsOn()
    {
        await using var play = new TestPlay();
        var (connection, bot) = await InTheWorkshopAsync(play, Amulet(20, 20));
        var activity = new SmithmagicActivity(play.Tables, Setups(Setup(SmithmagicRun.Exo, ExoTarget.ActionPoints)));
        var run = bot.StartActivity(activity);

        Assert.Equal(Use(508), await TestWalks.SentAsync(play, connection, 1));
        connection.Server(Result(SmithmagicResult.Failure, Amulet(20, 20)));
        Assert.Equal(Use(508), await TestWalks.SentAsync(play, connection, 2));
        connection.Server(Result(SmithmagicResult.Success, Amulet(20, 14, action: 1)));

        Assert.Equal(ActivityOutcome.Done, await TestWalks.AdvanceUntilDoneAsync(play.Time, run.Completion));
        Assert.Equal(2, connection.Sent.Count);
        Assert.Equal("Exo {0} found after {1} runes", activity.Report!.Ended!.Format.In(CultureInfo.InvariantCulture));
        Assert.Equal([(long)ActionLine, 2], activity.Report.Ended.Values.Select(value => value.Id));
        Assert.Equal((1, (int?)1), (activity.Report.Lines[^1].Value, activity.Report.Lines[^1].Goal));
    }

    [Fact]
    public async Task AnExoRunIsRecordedWithItsTriesKamasAndSuccessAndGivesTheItemsRate()
    {
        await using var play = new TestPlay();
        var (connection, bot) = await InTheWorkshopAsync(play, Amulet(20, 20));
        var prices = new TestItemPrices();
        var runs = new ExoRuns();
        ExoRun? last = null;

        runs.Recorded += recorded => last = recorded;
        prices.Set(TestPlay.ActionRuneId, 40_000);

        var activity = new SmithmagicActivity(play.Tables, Setups(Setup(SmithmagicRun.Exo, ExoTarget.ActionPoints)), prices, exoRuns: runs);
        var run = bot.StartActivity(activity);

        Assert.Equal(Use(508), await TestWalks.SentAsync(play, connection, 1));
        Assert.Equal((0, 0L), (activity.Session.ExoAttempts, activity.Session.ExoKamas));
        connection.Server(Result(SmithmagicResult.Failure, Amulet(20, 20)));
        Assert.Equal(Use(508), await TestWalks.SentAsync(play, connection, 2));

        // The workshop's counter as the run goes: one exo rune passed, its price spent (D637).
        Assert.Equal((1, 40_000L), (activity.Session.ExoAttempts, activity.Session.ExoKamas));
        connection.Server(Result(SmithmagicResult.Success, Amulet(20, 14, action: 1)));
        Assert.Equal(ActivityOutcome.Done, await TestWalks.AdvanceUntilDoneAsync(play.Time, run.Completion));

        // One run of the item, its two exo runes and their price, once: the record of the first rune was replaced.
        var rate = runs.RateOf(TestPlay.AmuletId, ActionLine);

        Assert.Equal(1, runs.Count);
        Assert.Equal((TestPlay.AmuletId, ActionLine, 2, 80_000L, true), (last!.ItemId, last.Characteristic, last.Attempts, last.Kamas, last.Success));
        Assert.Equal(new ExoRate(1, 2, 1), rate);
        Assert.Equal((2, 80_000L), (activity.Session.ExoAttempts, activity.Session.ExoKamas));
        Assert.Equal(0.5, rate!.Value.ChanceOf(ExoRate.DefaultChance));
    }

    [Fact]
    public async Task AnOvermageRunTriesItsLinesNormalRuneUntilTheLineReachesItsTargetAndIsRecordedApartFromExos()
    {
        await using var play = new TestPlay();
        var (connection, bot) = await InTheWorkshopAsync(play, Amulet(20, 20));
        var runs = new ExoRuns();
        var overmage = Setup() with { Lines = [new() { Characteristic = VitalityLine, Floor = 20 }, new() { Characteristic = ChanceLine, Floor = 22 }] };
        var activity = new SmithmagicActivity(play.Tables, Setups(overmage), exoRuns: runs);
        var run = bot.StartActivity(activity);

        // The chance, 20 at most, past it: a try fails, one takes, 21 of 22, then a failure and the last one that takes.
        foreach (var (step, result, chance) in new[] { (1, SmithmagicResult.Failure, 20), (2, SmithmagicResult.Success, 21), (3, SmithmagicResult.Failure, 21), (4, SmithmagicResult.Success, 22) })
        {
            Assert.Equal(Use(504), await TestWalks.SentAsync(play, connection, step));
            connection.Server(Result(result, Amulet(20, chance), pool: 2));
        }

        Assert.Equal(ActivityOutcome.Done, await TestWalks.AdvanceUntilDoneAsync(play.Time, run.Completion));
        Assert.Equal(4, connection.Sent.Count);
        Assert.Equal((SmithmagicEnd.OvermageReached, (int?)ChanceLine), (activity.Session.End, activity.Session.EndCharacteristic));
        Assert.Equal("Overmage {0} reached after {1} runes", activity.Report!.Ended!.Format.In(CultureInfo.InvariantCulture));
        Assert.Equal(4, activity.Session.ExoAttempts);
        Assert.Equal(new ExoRate(1, 4, 1), runs.RateOf(TestPlay.AmuletId, ChanceLine));
    }

    [Fact]
    public async Task AnExoOfALineTheItemHasNaturallyIsRefused()
    {
        await using var play = new TestPlay();
        var (connection, bot) = await InTheWorkshopAsync(play, Amulet(20, 20));
        var run = bot.StartActivity(new SmithmagicActivity(play.Tables, Setups(Setup(SmithmagicRun.Exo, ExoTarget.MovementPoints))));

        Assert.Equal(ActivityOutcome.Failed, await TestWalks.AdvanceUntilDoneAsync(play.Time, run.Completion));
        Assert.Empty(connection.Sent);
    }

    [Fact]
    public async Task ARuneAppliedPutInTheWorkshopIsNotTakenForTheItem()
    {
        await using var play = new TestPlay();
        var (connection, bot) = await InTheWorkshopAsync(play, Amulet(16, 20));
        var rune = new ExchangeObjectsAddedEvent { MagicPool = 0 };

        rune.Objects.Add(new InventoryObject { Item = new ObjectItem { Uid = 502, ItemId = TestPlay.PaVitalityRuneId, Quantity = 1 }, Position = InventoryItem.NotWorn });
        connection.Server(rune);
        await bot.ProcessedAsync();

        Assert.Equal(AmuletUid, bot.State.Workshop!.Item!.InstanceId);
    }

    [Fact]
    public async Task ARuneThePlayerAppliesIsThePlayersHandAndAnItemPutInIsNot()
    {
        await using var play = new TestPlay();
        var (_, bot) = await InTheWorkshopAsync(play, Amulet(16, 20));

        Assert.True(PlayerActions.Starts(bot.State, Use(501)));
        Assert.False(PlayerActions.Starts(bot.State, new ExchangeObjectMoveRequest { Uid = AmuletUid, Quantity = -1 }));
    }

    [Fact]
    public async Task ARunesBudgetStopsTheRunBeforeTheRuneThatWouldGoPastIt()
    {
        await using var play = new TestPlay();
        var (connection, bot) = await InTheWorkshopAsync(play, Amulet(16, 20));
        var activity = new SmithmagicActivity(play.Tables, Setups(Setup(maxRunes: 2)));
        var run = bot.StartActivity(activity);

        // Vitality stays below its floor: without its budget, the run would go on passing runes.
        Assert.Equal(Use(502), await TestWalks.SentAsync(play, connection, 1));
        connection.Server(Result(SmithmagicResult.Failure, Amulet(16, 20)));
        Assert.Equal(Use(502), await TestWalks.SentAsync(play, connection, 2));
        connection.Server(Result(SmithmagicResult.Failure, Amulet(16, 20)));

        Assert.Equal(ActivityOutcome.Stopped, await TestWalks.AdvanceUntilDoneAsync(play.Time, run.Completion));
        Assert.Equal(2, connection.Sent.Count);
        Assert.Equal(SmithmagicEnd.RunesBudget, activity.Session.End);
        Assert.Equal("Stopped after {0} runes: the setup allows no more", activity.Report!.Ended!.Format.In(CultureInfo.InvariantCulture));
    }

    [Fact]
    public async Task AKamasBudgetStopsBeforeTheRuneWhosePriceWouldGoPastItAndCountsWhatWasSpent()
    {
        await using var play = new TestPlay();
        var (connection, bot) = await InTheWorkshopAsync(play, Amulet(16, 20));
        var prices = new TestItemPrices();

        prices.Set(TestPlay.PaVitalityRuneId, 1_000);

        var activity = new SmithmagicActivity(play.Tables, Setups(Setup(maxKamas: 1_500)), prices);
        var run = bot.StartActivity(activity);

        // 1,000 kamas spent of 1,500: a second Pa Vi would make 2,000.
        Assert.Equal(Use(502), await TestWalks.SentAsync(play, connection, 1));
        connection.Server(Result(SmithmagicResult.Failure, Amulet(16, 20)));

        Assert.Equal(ActivityOutcome.Stopped, await TestWalks.AdvanceUntilDoneAsync(play.Time, run.Completion));
        Assert.Single(connection.Sent);
        Assert.Equal((SmithmagicEnd.KamasBudget, 1_000L, 0), (activity.Session.End!.Value, activity.Session.KamasSpent, activity.Session.Unpriced));
        Assert.Equal([1L, 1_000], activity.Report!.Ended!.Values.Select(value => value.Id));
    }

    [Fact]
    public async Task TheSessionCountsTheRunesByItemOutcomeAndPriceTheNewestFirst()
    {
        await using var play = new TestPlay();
        var (connection, bot) = await InTheWorkshopAsync(play, Amulet(16, 18));
        var prices = new TestItemPrices();

        prices.Set(TestPlay.PaVitalityRuneId, 2_500);

        var activity = new SmithmagicActivity(play.Tables, Setups(Setup()), prices);
        var run = bot.StartActivity(activity);

        // Chance's Pa Cha, of no price, fails and leaves half a weight of pool, then lands paid by it; then a Pa Vi lands.
        Assert.Equal(Use(505), await TestWalks.SentAsync(play, connection, 1));
        connection.Server(Result(SmithmagicResult.Failure, Amulet(16, 18), 0.5f));
        Assert.Equal(Use(505), await TestWalks.SentAsync(play, connection, 2));
        connection.Server(Result(SmithmagicResult.Success, Amulet(16, 20), 0.2f));
        Assert.Equal(Use(502), await TestWalks.SentAsync(play, connection, 3));
        connection.Server(Result(SmithmagicResult.Success, Amulet(20, 20), 0.2f));

        Assert.Equal(ActivityOutcome.Done, await TestWalks.AdvanceUntilDoneAsync(play.Time, run.Completion));

        var session = activity.Session;

        Assert.Equal(3, session.Runes);
        Assert.Equal(1, session.RunesUsed[TestPlay.PaVitalityRuneId]);
        Assert.Equal(2, session.RunesUsed[TestPlay.PaChanceRuneId]);
        Assert.Equal((1, 1, 1), (session.Criticals, session.Neutrals, session.Failures));
        Assert.Equal((2_500L, 2), (session.KamasSpent, session.Unpriced));
        Assert.Equal([TestPlay.PaVitalityRuneId, TestPlay.PaChanceRuneId, TestPlay.PaChanceRuneId], session.Steps.Select(step => step.Rune));
        Assert.Equal((16, 20, (long?)2_500), (session.Steps[0].Before, session.Steps[0].After, session.Steps[0].Price));
        Assert.Equal([50, 20, 20], session.Pools);
        Assert.Equal(SmithmagicEnd.Done, session.End);
        Assert.Equal(TestPlay.AmuletId, session.ItemId);
    }

    // x1 as before, three of the bot's pauses; x2 one of them, x3's time before; x3 two fifths of one, about half x3's time per
    // rune before, the server's answer of about 64 ms measured on 2026-12-03 counted in (D637).
    [Theory]
    [InlineData(SmithmagicPace.X1, 500, 1_500)]
    [InlineData(SmithmagicPace.X2, 500, 500)]
    [InlineData(SmithmagicPace.X3, 500, 200)]
    [InlineData(SmithmagicPace.X3, 100, 150)]
    [InlineData(SmithmagicPace.X2, 100, 150)]
    [InlineData(SmithmagicPace.X1, 40, 150)]
    public void APaceWaitsAMultipleOfTheBotsPauseBetweenStepsNeverUnderTheLeastAfterARune(SmithmagicPace pace, int betweenSteps, int milliseconds)
    {
        var delays = BotDelays.Measured with { BetweenSteps = TimeSpan.FromMilliseconds(betweenSteps) };

        Assert.Equal(TimeSpan.FromMilliseconds(milliseconds), SmithmagicActivity.PauseOf(pace, delays));
    }

    // The player's own pause, whatever the bot's: raised to the least, lowered to the most (D638).
    [Theory]
    [InlineData(800, 100, 800)]
    [InlineData(800, 2_000, 800)]
    [InlineData(100, 500, 150)]
    [InlineData(0, 500, 150)]
    [InlineData(20_000, 500, 10_000)]
    public void ACustomPaceWaitsItsOwnPauseBetweenTheLeastAndTheMostWhateverTheBotsPause(int customPause, int betweenSteps, int milliseconds)
    {
        var delays = BotDelays.Measured with { BetweenSteps = TimeSpan.FromMilliseconds(betweenSteps) };

        Assert.Equal(TimeSpan.FromMilliseconds(milliseconds), SmithmagicActivity.PauseOf(Setup(pace: SmithmagicPace.Custom, customPause: customPause), delays));
    }

    [Theory]
    [InlineData(SmithmagicPace.X1, 1_500, 60_000, SmithmagicSetup.DefaultCustomPause)]
    [InlineData(SmithmagicPace.X2, 500, 900, SmithmagicSetup.DefaultCustomPause)]
    [InlineData(SmithmagicPace.X3, 200, 400, SmithmagicSetup.DefaultCustomPause)]
    [InlineData(SmithmagicPace.Custom, 2_000, 2_400, 2_000)]
    [InlineData(SmithmagicPace.Custom, 150, 400, 50)]
    public async Task ASlowerPaceLetsMoreTimePassBetweenTwoRunes(SmithmagicPace pace, int least, int most, int customPause)
    {
        await using var play = new TestPlay();
        var (connection, bot) = await InTheWorkshopAsync(play, Amulet(16, 20));

        play.Bots.Delays = play.Bots.Delays with { BetweenSteps = TimeSpan.FromMilliseconds(500) };

        var run = bot.StartActivity(new SmithmagicActivity(play.Tables, Setups(Setup(pace: pace, customPause: customPause))));

        Assert.Equal(Use(502), await TestWalks.SentAsync(play, connection, 1));
        connection.Server(Result(SmithmagicResult.Failure, Amulet(16, 20)));
        await bot.ProcessedAsync();

        var answered = play.Time.GetUtcNow();

        await TestWalks.SentAsync(play, connection, 2);

        var waited = play.Time.GetUtcNow() - answered;

        Assert.InRange(waited, TimeSpan.FromMilliseconds(least), TimeSpan.FromMilliseconds(most));
        run.Stop();
        connection.Server(Result(SmithmagicResult.Failure, Amulet(16, 20)));
        Assert.Equal(ActivityOutcome.Stopped, await TestWalks.AdvanceUntilDoneAsync(play.Time, run.Completion));
    }
}
