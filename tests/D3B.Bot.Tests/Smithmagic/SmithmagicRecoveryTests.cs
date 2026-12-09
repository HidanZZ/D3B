using System.Globalization;
using D3B.Bot.Activities;
using D3B.Bot.Characters;
using D3B.Bot.Journal;
using D3B.Bot.Runtime;
using D3B.Bot.Smithmagic;
using D3B.Bot.Tests.Movement;
using D3B.Bot.Tests.Runtime;
using D3B.Data.Tests;
using D3B.Protocol.Game;

namespace D3B.Bot.Tests.Smithmagic;

/// <summary>
/// A workshop whose client view went stale, as the capture of 2026-12-03 shows it twice: a rune the server answers as
/// impossible, or one it keeps in the rune slot. The run opens the workshop again, notes it, and tries once more (D635).
/// </summary>
public sealed class SmithmagicRecoveryTests : IDisposable
{
    private const int Bought = 10;

    private readonly TemporaryDirectory _directory = new();

    public void Dispose()
    {
        _directory.Dispose();
    }

    // The amulet's vitality raised to 20, its chance at 20 already: one Pa Vi, from the stack of ten the bags hold, does it.
    private SmithmagicActivity Activity(TestPlay play)
    {
        var setups = new SmithmagicSetups(_directory.Combine(Guid.NewGuid().ToString("N")));

        setups.Save(new SmithmagicSetup { ItemId = TestPlay.AmuletId, Lines = [new() { Characteristic = 11, Floor = 20 }, new() { Characteristic = 13, Floor = 20 }], RefreshPrices = false });

        return new SmithmagicActivity(play.Tables, setups);
    }

    private static ExchangeObjectUseInWorkshopRequest Use()
    {
        return new ExchangeObjectUseInWorkshopRequest { Uid = TestRuneTrip.BoughtUid, Flag2 = true, Quantity = 1 };
    }

    // As the capture's 19 answers: result 0, nothing else, no rune spent.
    private static SmithmagicResultEvent Impossible()
    {
        return new SmithmagicResultEvent { Result = SmithmagicResult.Value0 };
    }

    private static SmithmagicResultEvent Result(SmithmagicResult result, int vitality)
    {
        return new SmithmagicResultEvent { Result = result, Details = new SmithmagicDetails { Item = TestRuneTrip.Amulet(vitality, 20), MagicPool = 0 } };
    }

    private static string[] Notes(BotActor bot)
    {
        return [.. bot.Journal.All().OfType<NoteEntry>().Select(note => note.Text)];
    }

    [Fact]
    public async Task AnImpossibleAnswerOpensTheWorkshopAgainNotesItAndTriesTheRuneOnceMore()
    {
        await using var play = new TestPlay();
        var (connection, bot) = await TestRuneTrip.InTheWorkshopAsync(play, Bought);
        var activity = Activity(play);
        var run = bot.StartActivity(activity);
        var trip = new TestRuneTrip(play, connection);

        Assert.Equal(Use(), await trip.NextAsync());
        connection.Server(Impossible());

        // Out of the workshop and in again, the amulet put back: every stack read anew, then the same rune again.
        await trip.ReopenAsync(Bought);
        Assert.Equal(Use(), await trip.NextAsync());
        connection.Server(Result(SmithmagicResult.Success, 20));

        Assert.Equal(ActivityOutcome.Done, await TestWalks.AdvanceUntilDoneAsync(play.Time, run.Completion));
        Assert.Equal((1, 1), (activity.Runes, activity.Session.Runes));
        Assert.Contains(TestPlay.PaVitalityRuneId.ToString(CultureInfo.CurrentCulture), Assert.Single(Notes(bot)), StringComparison.Ordinal);
    }

    [Fact]
    public async Task ASecondImpossibleAnswerInARowStopsTheRunSayingWhichRune()
    {
        await using var play = new TestPlay();
        var (connection, bot) = await TestRuneTrip.InTheWorkshopAsync(play, Bought);
        var activity = Activity(play);
        var run = bot.StartActivity(activity);
        var trip = new TestRuneTrip(play, connection);

        Assert.Equal(Use(), await trip.NextAsync());
        connection.Server(Impossible());
        await trip.ReopenAsync(Bought);
        Assert.Equal(Use(), await trip.NextAsync());
        connection.Server(Impossible());

        Assert.Equal(ActivityOutcome.Failed, await TestWalks.AdvanceUntilDoneAsync(play.Time, run.Completion));
        Assert.Equal(TestPlay.PaVitalityRuneId, Assert.IsType<ActivityException>(run.Failure).Reason!.Values.Single().Id);
        Assert.Equal((0, SmithmagicEnd.Paused), (activity.Runes, activity.Session.End));
        Assert.Equal(5, connection.Sent.Count);
    }

    [Fact]
    public async Task ARuneTheSlotKeepsOpensTheWorkshopAgainBeforeTheNextRune()
    {
        await using var play = new TestPlay();
        var (connection, bot) = await TestRuneTrip.InTheWorkshopAsync(play, Bought);
        var activity = Activity(play);
        var run = bot.StartActivity(activity);
        var trip = new TestRuneTrip(play, connection);

        // As at 00:08:59 in the capture: the slot takes the rune under a uid of its own, never given back, the result a failure.
        Assert.Equal(Use(), await trip.NextAsync());

        var kept = new ExchangeObjectsAddedEvent { MagicPool = 0 };

        kept.Objects.Add(new InventoryObject { Item = new ObjectItem { Uid = 421_506, ItemId = TestPlay.PaVitalityRuneId, Quantity = 1 }, Position = InventoryItem.NotWorn });
        connection.Server(kept);
        connection.Server(Result(SmithmagicResult.Failure, 16));

        // Not the next rune into a slot taken: out and in again first, the journal saying why.
        await trip.ReopenAsync(Bought);
        Assert.Equal(Use(), await trip.NextAsync());
        connection.Server(Result(SmithmagicResult.Success, 20));

        Assert.Equal(ActivityOutcome.Done, await TestWalks.AdvanceUntilDoneAsync(play.Time, run.Completion));
        Assert.Equal(2, activity.Runes);
        Assert.Single(Notes(bot));
    }

    [Fact]
    public async Task ARuneTheSlotGivesBackLeavesTheWorkshopOpen()
    {
        await using var play = new TestPlay();
        var (connection, bot) = await TestRuneTrip.InTheWorkshopAsync(play, Bought);
        var run = bot.StartActivity(Activity(play));
        var trip = new TestRuneTrip(play, connection);

        Assert.Equal(Use(), await trip.NextAsync());

        var put = new ExchangeObjectsAddedEvent { MagicPool = 0 };

        put.Objects.Add(new InventoryObject { Item = new ObjectItem { Uid = 421_506, ItemId = TestPlay.PaVitalityRuneId, Quantity = 1 }, Position = InventoryItem.NotWorn });
        connection.Server(put);
        connection.Server(new ExchangeObjectRemovedEvent { Uid = 421_506 });
        connection.Server(Result(SmithmagicResult.Failure, 16));

        Assert.Equal(Use(), await trip.NextAsync());
        connection.Server(Result(SmithmagicResult.Success, 20));

        Assert.Equal(ActivityOutcome.Done, await TestWalks.AdvanceUntilDoneAsync(play.Time, run.Completion));
        Assert.Empty(Notes(bot));
    }
}
