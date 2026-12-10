using D3B.Bot.Activities;
using D3B.Bot.Characters;
using D3B.Bot.Journal;
using D3B.Bot.Runtime;
using D3B.Bot.Smithmagic;
using D3B.Bot.Tests.Movement;
using D3B.Bot.Tests.Runtime;
using D3B.Data.Tests;
using D3B.Protocol.Game;
using Google.Protobuf;
using Microsoft.Extensions.DependencyInjection;

namespace D3B.Bot.Tests.Smithmagic;

/// <summary>A character's queue of objects, each forged one attempt at a time in turn, until each is done (D641).</summary>
public sealed class SmithmagicQueueTests : IDisposable
{
    private const int First = 901;
    private const int Second = 902;
    private const int Third = 903;
    private const int Plain = 904;
    private const int ActionRuneUid = 508;
    private const int ChanceRuneUid = 504;
    private const long ActionRunePrice = 40_000;

    private static readonly Guid _exoId = Guid.NewGuid();
    private static readonly Guid _standardId = Guid.NewGuid();
    private static readonly Guid _overmageId = Guid.NewGuid();

    private readonly TemporaryDirectory _directory = new();
    private readonly TestItemPrices _prices = new();
    private readonly ExoRuns _runs = new();
    private readonly SmithmagicItems _items = new();
    private readonly SmithmagicSetups _setups;
    private SmithmagicQueues _queues;
    private int _sent;

    public SmithmagicQueueTests()
    {
        _prices.Set(TestPlay.ActionRuneId, ActionRunePrice);
        _setups = new SmithmagicSetups(_directory.Combine("setups"));
        _queues = new SmithmagicQueues(_directory.Combine("queues"));

        // Two setups of the amulet: its lines at their targets then an exo of the action point; its lines to their targets alone.
        _setups.Save(new SmithmagicSetup { Id = _exoId, Name = "Exo PA", ItemId = TestPlay.AmuletId, Lines = [new() { Characteristic = 11, Floor = 20 }, new() { Characteristic = 13, Floor = 20 }], Run = SmithmagicRun.Exo, Exo = ExoTarget.ActionPoints, RefreshPrices = false });
        _setups.Save(new SmithmagicSetup { Id = _standardId, Name = "Standard", ItemId = TestPlay.AmuletId, Lines = [new() { Characteristic = 11, Floor = 20 }, new() { Characteristic = 13, Floor = 20 }], RefreshPrices = false });

        // The amulet's chance, 20 at most, taken to 22: an overmage, tried once its lines are done (D651).
        _setups.Save(new SmithmagicSetup { Id = _overmageId, Name = "Overmage", ItemId = TestPlay.AmuletId, Lines = [new() { Characteristic = 11, Floor = 20 }, new() { Characteristic = 13, Floor = 22 }], RefreshPrices = false });
    }

    public void Dispose()
    {
        _directory.Dispose();
    }

    private static ObjectItem Amulet(int uid, int vitality = 20, bool exo = false, int chance = 20)
    {
        var item = new ObjectItem { Uid = uid, ItemId = TestPlay.AmuletId, Quantity = 1 };

        item.Effects.Add(new ObjectEffect { ActionId = TestPlay.VitalityEffect, Integer = vitality });
        item.Effects.Add(new ObjectEffect { ActionId = TestPlay.ChanceEffect, Integer = exo ? 14 : chance });

        if (exo)
            item.Effects.Add(new ObjectEffect { ActionId = TestPlay.ActionEffect, Integer = 1 });

        return item;
    }

    private static SmithmagicResultEvent Result(SmithmagicResult result, ObjectItem item)
    {
        return new SmithmagicResultEvent { Result = result, Details = new SmithmagicDetails { Item = item, MagicPool = 0, Change = SmithmagicDetails.Types.MagicPoolChange.Unchanged } };
    }

    private static SmithmagicQueueEntry Entry(int uid, Guid setupId)
    {
        return new SmithmagicQueueEntry { ItemUid = uid, ItemId = TestPlay.AmuletId, SetupId = setupId };
    }

    // Beside the workshop, open with nothing in it: the action rune and the vitality's in the bags, with the objects.
    private static async Task<(TestConnection Connection, BotActor Bot)> BesideTheWorkshopAsync(TestPlay play, params ObjectItem[] objects)
    {
        var (connection, bot) = await play.EnterAsync(TestPlay.TreeCell + 14);
        var bags = TestRuneTrip.Bags(withAmulet: false, bought: 10);

        bags.Objects.Add(new InventoryObject { Item = new ObjectItem { Uid = ActionRuneUid, ItemId = TestPlay.ActionRuneId, Quantity = 40 }, Position = InventoryItem.NotWorn });
        bags.Objects.Add(objects.Select(item => new InventoryObject { Item = item, Position = InventoryItem.NotWorn }));
        connection.Server(TestRuneTrip.Workshop(TestPlay.TreeCell + 14));
        connection.Server(bags);
        connection.Server(new WorkshopStartedEvent { SkillId = TestRuneTrip.WorkshopSkill });
        await bot.ProcessedAsync();

        return (connection, bot);
    }

    private SmithmagicActivity Activity(TestPlay play)
    {
        return new SmithmagicActivity(play.Tables, _setups, _prices, exoRuns: _runs, items: _items, queues: _queues);
    }

    private void Queue(BotActor bot, params SmithmagicQueueEntry[] entries)
    {
        _queues.Update(bot.State.Key, queue => entries.Aggregate(queue, (now, entry) => now.Add(entry)));
    }

    private async Task<IMessage> NextAsync(TestPlay play, TestConnection connection)
    {
        return await TestWalks.SentAsync(play, connection, ++_sent);
    }

    // The run takes the workshop's object back to the bags, if it holds one, and puts the next in, the workshop left open.
    private async Task PutInAsync(TestPlay play, TestConnection connection, int? held, ObjectItem item)
    {
        if (held is { } taken)
        {
            Assert.Equal(new ExchangeObjectMoveRequest { Uid = taken, Quantity = -1 }, await NextAsync(play, connection));
            connection.Server(new ExchangeObjectRemovedEvent { Uid = taken });
        }

        var added = new ExchangeObjectsAddedEvent { MagicPool = 0 };

        added.Objects.Add(new InventoryObject { Item = item, Position = InventoryItem.NotWorn });
        Assert.Equal(new ExchangeObjectMoveRequest { Uid = item.Uid, Quantity = 1 }, await NextAsync(play, connection));
        connection.Server(added);
    }

    // One exo rune on the object in the workshop, which takes or not.
    private async Task ExoAsync(TestPlay play, TestConnection connection, int uid, bool takes)
    {
        Assert.Equal(new ExchangeObjectUseInWorkshopRequest { Uid = ActionRuneUid, Flag2 = true, Quantity = 1 }, await NextAsync(play, connection));
        connection.Server(Result(takes ? SmithmagicResult.Success : SmithmagicResult.Failure, Amulet(uid, exo: takes)));
    }

    [Fact]
    public async Task ThreeExoObjectsAreTriedOnceEachInTurnAndOneWhoseExoTookIsPassedFromThenOn()
    {
        await using var play = new TestPlay();
        var (connection, bot) = await BesideTheWorkshopAsync(play, Amulet(First), Amulet(Second), Amulet(Third));

        Queue(bot, Entry(First, _exoId), Entry(Second, _exoId), Entry(Third, _exoId));

        var activity = Activity(play);
        var run = bot.StartActivity(activity);

        // First round: no exo takes.
        await PutInAsync(play, connection, null, Amulet(First));
        await ExoAsync(play, connection, First, takes: false);
        await PutInAsync(play, connection, First, Amulet(Second));
        await ExoAsync(play, connection, Second, takes: false);
        await PutInAsync(play, connection, Second, Amulet(Third));
        await ExoAsync(play, connection, Third, takes: false);

        // Second round: the first's and the third's take.
        await PutInAsync(play, connection, Third, Amulet(First));
        await ExoAsync(play, connection, First, takes: true);
        await PutInAsync(play, connection, First, Amulet(Second));
        await ExoAsync(play, connection, Second, takes: false);
        await PutInAsync(play, connection, Second, Amulet(Third));
        await ExoAsync(play, connection, Third, takes: true);

        // Third round: the second alone.
        await PutInAsync(play, connection, Third, Amulet(Second));
        await ExoAsync(play, connection, Second, takes: true);

        Assert.Equal(ActivityOutcome.Done, await TestWalks.AdvanceUntilDoneAsync(play.Time, run.Completion));
        Assert.Equal(_sent, connection.Sent.Count);
        Assert.Equal(SmithmagicEnd.QueueDone, activity.Session.End);

        var queue = _queues.Of(bot.State.Key);

        Assert.All(queue.Entries, entry => Assert.Equal(SmithmagicQueueStatus.Done, entry.Status));
        Assert.Null(queue.Current);

        // Each object's own exo tries, each counted once, and their kamas.
        Assert.Equal(
            new[] { (2, 2 * ActionRunePrice), (3, 3 * ActionRunePrice), (2, 2 * ActionRunePrice) },
            new[] { First, Second, Third }.Select(uid => _items.Find(new SmithmagicItemKey(uid, TestPlay.AmuletId))!).Select(totals => (totals.ExoAttempts, totals.KamasSpent)));
    }

    // One chance rune on the object in the workshop, an overmage's try, which takes or not.
    private async Task OvermageAsync(TestPlay play, TestConnection connection, int uid, int chance, bool takes)
    {
        Assert.Equal(new ExchangeObjectUseInWorkshopRequest { Uid = ChanceRuneUid, Flag2 = true, Quantity = 1 }, await NextAsync(play, connection));
        connection.Server(Result(takes ? SmithmagicResult.Success : SmithmagicResult.Failure, Amulet(uid, chance: takes ? chance + 1 : chance)));
    }

    [Fact]
    public async Task TwoOvermageObjectsAreTriedOnceEachInTurnUntilEachReachesItsTarget()
    {
        await using var play = new TestPlay();
        var (connection, bot) = await BesideTheWorkshopAsync(play, Amulet(First), Amulet(Second));

        Queue(bot, Entry(First, _overmageId), Entry(Second, _overmageId));

        var activity = Activity(play);
        var run = bot.StartActivity(activity);

        // First round: the first's rune fails, the second's takes, 21 of 22.
        await PutInAsync(play, connection, null, Amulet(First));
        await OvermageAsync(play, connection, First, 20, takes: false);
        await PutInAsync(play, connection, First, Amulet(Second));
        await OvermageAsync(play, connection, Second, 20, takes: true);

        // Second round: one try each again, the second reaching its target.
        await PutInAsync(play, connection, Second, Amulet(First));
        await OvermageAsync(play, connection, First, 20, takes: true);
        await PutInAsync(play, connection, First, Amulet(Second, chance: 21));
        await OvermageAsync(play, connection, Second, 21, takes: true);

        // Third round: the first alone reaches its own.
        await PutInAsync(play, connection, Second, Amulet(First, chance: 21));
        await OvermageAsync(play, connection, First, 21, takes: true);

        Assert.Equal(ActivityOutcome.Done, await TestWalks.AdvanceUntilDoneAsync(play.Time, run.Completion));
        Assert.Equal(_sent, connection.Sent.Count);
        Assert.Equal(SmithmagicEnd.QueueDone, activity.Session.End);
        Assert.All(_queues.Of(bot.State.Key).Entries, entry => Assert.Equal(SmithmagicQueueStatus.Done, entry.Status));

        // Each object's tries, kept as the chance's runs of the amulet, apart from its exos.
        Assert.Equal([3, 2], new[] { First, Second }.Select(uid => _items.Find(new SmithmagicItemKey(uid, TestPlay.AmuletId))!.ExoAttempts));
        Assert.Equal(new ExoRate(2, 5, 2), _runs.RateOf(TestPlay.AmuletId, 13));
        Assert.Null(_runs.RateOf(TestPlay.AmuletId, 1));
    }

    [Fact]
    public async Task AnObjectOfAStandardSetupIsForgedToItsEndBeforeTheNext()
    {
        await using var play = new TestPlay();
        var (connection, bot) = await BesideTheWorkshopAsync(play, Amulet(Plain, vitality: 16), Amulet(First));

        Queue(bot, Entry(Plain, _standardId), Entry(First, _exoId));

        var run = bot.StartActivity(Activity(play));

        // The vitality's rune fails, then takes: the object's lines are at their targets.
        await PutInAsync(play, connection, null, Amulet(Plain, vitality: 16));
        Assert.Equal(TestRuneTrip.BoughtUid, Assert.IsType<ExchangeObjectUseInWorkshopRequest>(await NextAsync(play, connection)).Uid);
        connection.Server(Result(SmithmagicResult.Failure, Amulet(Plain, vitality: 16)));
        Assert.Equal(TestRuneTrip.BoughtUid, Assert.IsType<ExchangeObjectUseInWorkshopRequest>(await NextAsync(play, connection)).Uid);
        connection.Server(Result(SmithmagicResult.Success, Amulet(Plain)));

        await PutInAsync(play, connection, Plain, Amulet(First));
        await ExoAsync(play, connection, First, takes: true);

        Assert.Equal(ActivityOutcome.Done, await TestWalks.AdvanceUntilDoneAsync(play.Time, run.Completion));
        Assert.Equal(_sent, connection.Sent.Count);
        Assert.All(_queues.Of(bot.State.Key).Entries, entry => Assert.Equal(SmithmagicQueueStatus.Done, entry.Status));
    }

    [Fact]
    public async Task AnObjectNoLongerInTheBagsIsPassedWithANote()
    {
        await using var play = new TestPlay();
        var (connection, bot) = await BesideTheWorkshopAsync(play, Amulet(First));

        Queue(bot, Entry(950, _exoId), Entry(First, _exoId));

        var run = bot.StartActivity(Activity(play));

        await PutInAsync(play, connection, null, Amulet(First));
        await ExoAsync(play, connection, First, takes: true);

        Assert.Equal(ActivityOutcome.Done, await TestWalks.AdvanceUntilDoneAsync(play.Time, run.Completion));

        var queue = _queues.Of(bot.State.Key);

        Assert.Equal((SmithmagicQueueStatus.Missing, SmithmagicQueueStatus.Done), (queue.Find(950)!.Status, queue.Find(First)!.Status));
        Assert.Single(bot.Journal.All(), entry => entry is NoteEntry note && note.Text.StartsWith(TestPlay.AmuletId.ToString(System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal));
    }

    [Fact]
    public async Task AQueueReadAgainAfterARestartGoesOnFromTheObjectItWasAt()
    {
        await using var play = new TestPlay();
        var (connection, bot) = await BesideTheWorkshopAsync(play, Amulet(First), Amulet(Second), Amulet(Third));

        Queue(bot, Entry(First, _exoId), Entry(Second, _standardId), Entry(Third, _exoId));
        _queues.Update(bot.State.Key, queue => queue.With(First, entry => entry with { Status = SmithmagicQueueStatus.Done }) with { Current = Third, Paused = true });

        var before = _queues.Of(bot.State.Key);

        _queues = new SmithmagicQueues(_directory.Combine("queues"));

        var after = _queues.Of(bot.State.Key);

        Assert.Equal(before.Entries, after.Entries);
        Assert.Equal((Third, true), (after.Current, after.Paused));

        // Started again: the third first, where it was, then the second, its lines already at their targets.
        var run = bot.StartActivity(Activity(play));

        await PutInAsync(play, connection, null, Amulet(Third));
        await ExoAsync(play, connection, Third, takes: true);
        await PutInAsync(play, connection, Third, Amulet(Second));

        Assert.Equal(ActivityOutcome.Done, await TestWalks.AdvanceUntilDoneAsync(play.Time, run.Completion));
        Assert.Equal(_sent, connection.Sent.Count);
    }

    [Fact]
    public async Task AnObjectsTotalsGoOnFromARunBeforeItsQueueWithItsExoRunCountedOnce()
    {
        await using var play = new TestPlay();
        var (connection, bot) = await BesideTheWorkshopAsync(play, Amulet(First));
        var key = new SmithmagicItemKey(First, TestPlay.AmuletId);

        // A run on the object the player put in, its exo setup chosen, stopped after one exo rune.
        var added = new ExchangeObjectsAddedEvent { MagicPool = 0 };

        added.Objects.Add(new InventoryObject { Item = Amulet(First), Position = InventoryItem.NotWorn });
        connection.Server(added);
        await bot.ProcessedAsync();
        _setups.Choose(_exoId);

        var alone = bot.StartActivity(new SmithmagicActivity(play.Tables, _setups, _prices, exoRuns: _runs, items: _items));

        await ExoAsync(play, connection, First, takes: false);
        alone.Stop();
        Assert.Equal(ActivityOutcome.Stopped, await TestWalks.AdvanceUntilDoneAsync(play.Time, alone.Completion));

        var earlier = _items.Find(key)!;

        // Then queued: forged where it is, its exo taking on its second try.
        Queue(bot, Entry(First, _exoId));

        var run = bot.StartActivity(Activity(play));

        await ExoAsync(play, connection, First, takes: true);
        Assert.Equal(ActivityOutcome.Done, await TestWalks.AdvanceUntilDoneAsync(play.Time, run.Completion));

        var totals = _items.Find(key)!;

        Assert.Equal((2, 2, 2 * ActionRunePrice), (totals.Count, totals.ExoAttempts, totals.KamasSpent));
        Assert.Equal(earlier.ExoRunId, totals.ExoRunId);
        Assert.Equal(1, _runs.Count);
        Assert.Equal(new ExoRate(1, 2, 1), _runs.RateOf(TestPlay.AmuletId, 1));
    }

    [Fact]
    public async Task TheSmithmagicOfAProfilePlaysItsCharactersQueue()
    {
        await using var play = new TestPlay();
        var (connection, bot) = await BesideTheWorkshopAsync(play, Amulet(First), Amulet(Second));

        Queue(bot, Entry(Second, _exoId));

        var services = new ServiceCollection().AddSingleton(play.Tables).AddSingleton(_setups).AddSingleton(_queues);

        SmithmagicModule.Register(services);

        await using var provider = services.BuildServiceProvider();
        var definition = provider.GetServices<ActivityDefinition>().Single(definition => definition.Id == SmithmagicModule.ActivityId);
        var activity = Assert.IsType<SmithmagicActivity>(definition.Create(provider));
        var run = bot.StartActivity(activity);

        await PutInAsync(play, connection, null, Amulet(Second));
        await ExoAsync(play, connection, Second, takes: true);

        Assert.Equal(ActivityOutcome.Done, await TestWalks.AdvanceUntilDoneAsync(play.Time, run.Completion));
        Assert.True(activity.PlaysQueue);
        Assert.Equal(SmithmagicQueueStatus.Done, _queues.Of(bot.State.Key).Find(Second)!.Status);
    }
}
