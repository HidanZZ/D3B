using D3B.Bot.Activities;
using D3B.Bot.Characters;
using D3B.Bot.Runtime;
using D3B.Bot.Smithmagic;
using D3B.Bot.Tests.Movement;
using D3B.Bot.Tests.Runtime;
using D3B.Data.Tests;
using D3B.Protocol.Game;

namespace D3B.Bot.Tests.Smithmagic;

/// <summary>Each object's totals over its runs, by its uid, which a run started again on it goes on with (D639).</summary>
public sealed class SmithmagicItemTotalsTests : IDisposable
{
    private const int AmuletUid = 900;
    private const int ActionLine = 1;
    private const long ActionRunePrice = 40_000;

    private readonly TemporaryDirectory _directory = new();
    private readonly TestItemPrices _prices = new();
    private readonly ExoRuns _runs = new();
    private readonly SmithmagicItems _items = new();
    private SmithmagicSetups? _setups;

    public SmithmagicItemTotalsTests()
    {
        _prices.Set(TestPlay.ActionRuneId, ActionRunePrice);
    }

    public void Dispose()
    {
        _directory.Dispose();
    }

    private static ObjectItem Amulet(int uid = AmuletUid, int action = 0)
    {
        var item = new ObjectItem { Uid = uid, ItemId = TestPlay.AmuletId, Quantity = 1 };

        item.Effects.Add(new ObjectEffect { ActionId = TestPlay.VitalityEffect, Integer = 20 });
        item.Effects.Add(new ObjectEffect { ActionId = TestPlay.ChanceEffect, Integer = action > 0 ? 14 : 20 });

        if (action > 0)
            item.Effects.Add(new ObjectEffect { ActionId = TestPlay.ActionEffect, Integer = action });

        return item;
    }

    private static SmithmagicResultEvent Result(SmithmagicResult result, ObjectItem item)
    {
        return new SmithmagicResultEvent { Result = result, Details = new SmithmagicDetails { Item = item, MagicPool = 0, Change = SmithmagicDetails.Types.MagicPoolChange.Unchanged } };
    }

    private static ExchangeObjectUseInWorkshopRequest Use()
    {
        return new ExchangeObjectUseInWorkshopRequest { Uid = 508, Flag2 = true, Quantity = 1 };
    }

    // The amulet's lines at their targets: an exo run of the action point passes the action rune from its first rune on.
    private SmithmagicActivity Activity(TestPlay play)
    {
        if (_setups is null)
        {
            _setups = new SmithmagicSetups(_directory.Combine("setups"));
            _setups.Save(new SmithmagicSetup
            {
                ItemId = TestPlay.AmuletId,
                Lines = [new() { Characteristic = 11, Floor = 20 }, new() { Characteristic = 13, Floor = 20 }],
                Run = SmithmagicRun.Exo,
                Exo = ExoTarget.ActionPoints,
                RefreshPrices = false,
            });
        }

        return new SmithmagicActivity(play.Tables, _setups, _prices, exoRuns: _runs, items: _items);
    }

    private static async Task<(TestConnection Connection, BotActor Bot)> InTheWorkshopAsync(TestPlay play)
    {
        var (connection, bot) = await play.EnterAsync(301);
        var inventory = new InventoryContentEvent();

        inventory.Objects.Add(new InventoryObject { Item = new ObjectItem { Uid = 508, ItemId = TestPlay.ActionRuneId, Quantity = 40 }, Position = InventoryItem.NotWorn });
        connection.Server(inventory);
        connection.Server(new WorkshopStartedEvent { SkillId = 168 });
        await PutInAsync(connection, bot, Amulet());

        return (connection, bot);
    }

    private static async Task PutInAsync(TestConnection connection, BotActor bot, ObjectItem item)
    {
        var added = new ExchangeObjectsAddedEvent { MagicPool = 0 };

        added.Objects.Add(new InventoryObject { Item = item, Position = InventoryItem.NotWorn });
        connection.Server(added);
        await bot.ProcessedAsync();
    }

    // The player takes the object out of the workshop and puts another, or the same, in.
    private static async Task SwapAsync(TestConnection connection, BotActor bot, int outUid, ObjectItem put)
    {
        connection.Server(new ExchangeObjectRemovedEvent { Uid = outUid });
        await PutInAsync(connection, bot, put);
    }

    // One rune passed and failed, the run stopped as it came back.
    private async Task<SmithmagicActivity> OneRuneAsync(TestPlay play, TestConnection connection, BotActor bot)
    {
        var activity = Activity(play);
        var run = bot.StartActivity(activity);
        var sent = connection.Sent.Count;

        Assert.Equal(Use(), await TestWalks.SentAsync(play, connection, sent + 1));
        run.Stop();
        connection.Server(Result(SmithmagicResult.Failure, Amulet(bot.State.Workshop!.Item!.InstanceId)));
        Assert.Equal(ActivityOutcome.Stopped, await TestWalks.AdvanceUntilDoneAsync(play.Time, run.Completion));

        return activity;
    }

    [Fact]
    public async Task ARunStartedAgainOnTheSameObjectAfterAnErrorGoesOnWithItsTotalsAndItsExoRunCountedOnce()
    {
        await using var play = new TestPlay();
        var (connection, bot) = await InTheWorkshopAsync(play);
        var first = Activity(play);
        var failed = bot.StartActivity(first);

        // A rune failed, then the server answers the next for another object: the run fails closed, its rune counted.
        Assert.Equal(Use(), await TestWalks.SentAsync(play, connection, 1));
        connection.Server(Result(SmithmagicResult.Failure, Amulet()));
        Assert.Equal(Use(), await TestWalks.SentAsync(play, connection, 2));
        connection.Server(Result(SmithmagicResult.Failure, Amulet(AmuletUid + 1)));
        Assert.Equal(ActivityOutcome.Failed, await TestWalks.AdvanceUntilDoneAsync(play.Time, failed.Completion));
        Assert.Equal(1, _items.Find(new SmithmagicItemKey(AmuletUid, TestPlay.AmuletId))!.Count);

        // The player puts the same amulet back and starts again: two runes, the exo on the second.
        await SwapAsync(connection, bot, AmuletUid + 1, Amulet());

        var second = Activity(play);
        var run = bot.StartActivity(second);

        Assert.Equal(Use(), await TestWalks.SentAsync(play, connection, 3));
        connection.Server(Result(SmithmagicResult.Failure, Amulet()));
        Assert.Equal(Use(), await TestWalks.SentAsync(play, connection, 4));
        connection.Server(Result(SmithmagicResult.Success, Amulet(action: 1)));
        Assert.Equal(ActivityOutcome.Done, await TestWalks.AdvanceUntilDoneAsync(play.Time, run.Completion));

        var totals = _items.Find(new SmithmagicItemKey(AmuletUid, TestPlay.AmuletId))!;

        // The object's three runes, their kamas and exo tries; the run's own two; one exo run of three tries, once.
        Assert.Equal((3, 3 * ActionRunePrice, 3, 3 * ActionRunePrice), (totals.Count, totals.KamasSpent, totals.ExoAttempts, totals.ExoKamas));
        Assert.Equal(new SmithmagicRuneTotal(3, 3 * ActionRunePrice), totals.Runes[TestPlay.ActionRuneId]);
        Assert.Equal((2, 2 * ActionRunePrice, 2, 2 * ActionRunePrice), (second.Session.Runes, second.Session.KamasSpent, second.Session.ExoAttempts, second.Session.ExoKamas));
        Assert.Equal(1, _runs.Count);
        Assert.Equal(new ExoRate(1, 3, 1), _runs.RateOf(TestPlay.AmuletId, ActionLine));
        Assert.Equal(totals.ExoRunId, _runs.Find(totals.ExoRunId!.Value)!.Id);

        // First and last seen across the runs; the time spent between the runes of each, not between the runs.
        Assert.Equal((first.Session.FirstAt, second.Session.LastAt), (totals.FirstAt, totals.LastAt));
        Assert.Equal(second.Session.LastAt - second.Session.FirstAt, totals.Duration);
    }

    [Fact]
    public async Task AnotherObjectOfTheSameItemStartsAtZeroWithItsOwnExoRun()
    {
        await using var play = new TestPlay();
        var (connection, bot) = await InTheWorkshopAsync(play);

        await OneRuneAsync(play, connection, bot);
        await SwapAsync(connection, bot, AmuletUid, Amulet(AmuletUid + 7));

        var other = await OneRuneAsync(play, connection, bot);
        var first = _items.Find(new SmithmagicItemKey(AmuletUid, TestPlay.AmuletId))!;
        var second = _items.Find(new SmithmagicItemKey(AmuletUid + 7, TestPlay.AmuletId))!;

        Assert.Equal((1, ActionRunePrice, 1), (first.Count, first.KamasSpent, first.ExoAttempts));
        Assert.Equal((1, ActionRunePrice, 1), (second.Count, second.KamasSpent, second.ExoAttempts));
        Assert.Equal(AmuletUid + 7, other.Session.ItemUid);
        Assert.NotEqual(first.ExoRunId, second.ExoRunId);
        Assert.Equal(new ExoRate(2, 2, 0), _runs.RateOf(TestPlay.AmuletId, ActionLine));
    }

    [Fact]
    public async Task AnObjectSetBackToZeroStartsAgainWithANewExoRunAndTheRateKeepsTheOld()
    {
        await using var play = new TestPlay();
        var (connection, bot) = await InTheWorkshopAsync(play);
        var key = new SmithmagicItemKey(AmuletUid, TestPlay.AmuletId);
        var changed = new List<SmithmagicItemKey>();

        await OneRuneAsync(play, connection, bot);
        await OneRuneAsync(play, connection, bot);

        var before = _items.Find(key)!;

        _items.Changed += changed.Add;
        _items.Reset(key);

        Assert.Null(_items.Find(key));
        Assert.Equal([key], changed);

        await OneRuneAsync(play, connection, bot);

        var after = _items.Find(key)!;

        Assert.Equal((2, 2), (before.Count, before.ExoAttempts));
        Assert.Equal((1, ActionRunePrice, 1), (after.Count, after.KamasSpent, after.ExoAttempts));
        Assert.NotEqual(before.ExoRunId, after.ExoRunId);
        Assert.Equal(new ExoRate(2, 3, 0), _runs.RateOf(TestPlay.AmuletId, ActionLine));
    }
}
