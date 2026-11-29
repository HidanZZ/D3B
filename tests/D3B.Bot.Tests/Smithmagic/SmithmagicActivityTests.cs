using System.Globalization;
using D3B.Bot.Activities;
using D3B.Bot.Characters;
using D3B.Bot.Runtime;
using D3B.Bot.Settings;
using D3B.Bot.Smithmagic;
using D3B.Bot.Tests.Movement;
using D3B.Bot.Tests.Runtime;
using D3B.Protocol.Game;

namespace D3B.Bot.Tests.Smithmagic;

public sealed class SmithmagicActivityTests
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

    private static readonly RuneLine[] _lines = [new() { Characteristic = VitalityLine, Floor = 20 }, new() { Characteristic = ChanceLine, Floor = 20 }];

    private static SmithmagicSettings Settings(SmithmagicRun run = SmithmagicRun.Standard, ExoTarget exo = ExoTarget.ActionPoints, DropStop drop = DropStop.Never, int item = TestPlay.AmuletId)
    {
        return new SmithmagicSettings { Item = item, Lines = _lines, Run = run, Exo = exo, StopOnDrop = drop };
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
        var activity = new SmithmagicActivity(Settings(), play.Tables);
        var run = bot.StartActivity(activity);

        // Vitality 16 of 20, below its floor: DofusFM's Pa Vi, as the earlier tool chose it.
        Assert.Equal(Use(502), await TestWalks.SentAsync(play, connection, 1));
        connection.Server(Result(SmithmagicResult.Success, Amulet(20, 20)));
        connection.Server(new ObjectQuantityEvent { Object = new ObjectQuantity { Uid = 502, Quantity = 9 } });

        Assert.Equal(ActivityOutcome.Done, await TestWalks.AdvanceUntilDoneAsync(play.Time, run.Completion));
        Assert.Single(connection.Sent);
        Assert.Equal(1, activity.Runes);
        Assert.Equal(9, bot.State.Inventory[502].Quantity);
        Assert.Equal(["Runes {0}", "SC {0}", "SN {0}", "EC {0}", "Reliquat {0}"], Texts(activity));
        Assert.Equal([1, 1, 0, 0, 0], activity.Report!.Counts.Select(count => (int)count.Text.Values[0].Id));
        Assert.Equal("Done after {0} runes: no rune is left to pass", activity.Report.Ended!.Format.In(CultureInfo.InvariantCulture));
        Assert.Equal([(20, (int?)20), (20, 20), (0, null)], activity.Report.Lines.Select(line => (line.Value, line.Goal)));
    }

    [Fact]
    public async Task AnotherItemInTheWorkshopThanTheProfilesStopsTheRunBeforeAnyRune()
    {
        await using var play = new TestPlay();
        var (connection, bot) = await InTheWorkshopAsync(play, Amulet(16, 20));
        var run = bot.StartActivity(new SmithmagicActivity(Settings(item: TestPlay.Ash), play.Tables));

        Assert.Equal(ActivityOutcome.Failed, await TestWalks.AdvanceUntilDoneAsync(play.Time, run.Completion));
        Assert.Empty(connection.Sent);
        Assert.True(Assert.IsType<ActivityException>(run.Failure).IsFinal);
    }

    [Fact]
    public async Task AResultForAnotherItemPausesFailClosed()
    {
        await using var play = new TestPlay();
        var (connection, bot) = await InTheWorkshopAsync(play, Amulet(16, 20));
        var run = bot.StartActivity(new SmithmagicActivity(Settings(), play.Tables));

        Assert.Equal(Use(502), await TestWalks.SentAsync(play, connection, 1));
        connection.Server(Result(SmithmagicResult.Success, Amulet(20, 20, uid: AmuletUid + 1)));

        Assert.Equal(ActivityOutcome.Failed, await TestWalks.AdvanceUntilDoneAsync(play.Time, run.Completion));
        Assert.Single(connection.Sent);

        var failure = Assert.IsType<ActivityException>(run.Failure);

        Assert.True(failure.IsFinal);
        Assert.Contains("changed during the run", failure.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AStopAskedWhileARuneIsInFlightWaitsForItsResultThenStopsBeforeTheNext()
    {
        await using var play = new TestPlay();
        var (connection, bot) = await InTheWorkshopAsync(play, Amulet(16, 20));
        var activity = new SmithmagicActivity(Settings(), play.Tables);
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
        var activity = new SmithmagicActivity(Settings(drop: DropStop.MovementPoints), play.Tables);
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
        var activity = new SmithmagicActivity(Settings(SmithmagicRun.Exo, ExoTarget.ActionPoints), play.Tables);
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
    public async Task AnExoOfALineTheItemHasNaturallyIsRefused()
    {
        await using var play = new TestPlay();
        var (connection, bot) = await InTheWorkshopAsync(play, Amulet(20, 20));
        var run = bot.StartActivity(new SmithmagicActivity(Settings(SmithmagicRun.Exo, ExoTarget.MovementPoints), play.Tables));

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
    public async Task ARuneThePlayerAppliesIsThePlayersHand()
    {
        await using var play = new TestPlay();
        var (_, bot) = await InTheWorkshopAsync(play, Amulet(16, 20));

        Assert.True(PlayerActions.Starts(bot.State, Use(501)));
        Assert.True(PlayerActions.Starts(bot.State, new ExchangeObjectMoveRequest { Uid = AmuletUid, Quantity = -1 }));
    }
}
