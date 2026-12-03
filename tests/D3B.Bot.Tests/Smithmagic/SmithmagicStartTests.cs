using System.Globalization;
using D3B.Bot.Activities;
using D3B.Bot.Smithmagic;
using D3B.Bot.Tests.Movement;
using D3B.Bot.Tests.Runtime;
using D3B.Data.Tests;
using D3B.Protocol.Game;

namespace D3B.Bot.Tests.Smithmagic;

/// <summary>A run started from a saved setup anywhere: its item taken to the nearest workshop for it, put in, then forged; or ended saying why (D609).</summary>
public sealed class SmithmagicStartTests : IDisposable
{
    private readonly TemporaryDirectory _directory = new();

    public void Dispose()
    {
        _directory.Dispose();
    }

    private SmithmagicActivity Activity(TestPlay play, int itemUid = TestRuneTrip.AmuletUid)
    {
        var setups = new SmithmagicSetups(_directory.Combine(Guid.NewGuid().ToString("N")));

        setups.Save(new SmithmagicSetup { ItemId = TestPlay.AmuletId, Lines = [new() { Characteristic = 11, Floor = 20 }, new() { Characteristic = 13, Floor = 20 }], RefreshPrices = false });

        return new SmithmagicActivity(play.Tables, setups, null, new SmithmagicStart(TestPlay.AmuletId, itemUid));
    }

    [Fact]
    public async Task TheWorkshopsAreTheirHintsMapsAndAnAmuletIsForgedWithTheJewellersSkill()
    {
        await using var play = new TestPlay();

        Assert.Null(SmithmagicWorkshops.TryGetSkill(play.Tables, TestPlay.AmuletId, out var skill));
        Assert.Equal(TestRuneTrip.WorkshopSkill, skill);
        Assert.Equal(WorkshopEnd.NoSkill, SmithmagicWorkshops.TryGetSkill(play.Tables, TestPlay.Ash, out _));
        Assert.Equal([TestPlay.EastMapId], SmithmagicWorkshops.Maps(play.Tables, play.World.Graph, play.World.Atlas));
    }

    [Fact]
    public async Task FromAPlainMapTheRunTakesTheItemToTheNearestWorkshopForItPutsItInAndPassesItsFirstRune()
    {
        await using var play = new TestPlay();
        var (connection, bot) = await play.EnterAsync(TestPlay.TreeCell + 14);

        connection.Server(TestRuneTrip.Bags(withAmulet: true, bought: 10));
        await bot.ProcessedAsync();

        var activity = Activity(play);
        var run = bot.StartActivity(activity);
        var trip = new TestRuneTrip(play, connection);

        await trip.ToTheEastWorkshopAsync(bought: 10);
        Assert.Equal(TestRuneTrip.BoughtUid, Assert.IsType<ExchangeObjectUseInWorkshopRequest>(await trip.NextAsync()).Uid);
        connection.Server(new SmithmagicResultEvent { Result = SmithmagicResult.Success, Details = new SmithmagicDetails { Item = TestRuneTrip.Amulet(20, 20), MagicPool = 0 } });

        Assert.Equal(ActivityOutcome.Done, await TestWalks.AdvanceUntilDoneAsync(play.Time, run.Completion));
        Assert.Equal((1, SmithmagicEnd.Done, (WorkshopPhase?)null), (activity.Runes, activity.Session.End, activity.Session.Workshop));
        Assert.Equal(TestPlay.EastMapId, bot.State.MapId);
    }

    [Fact]
    public async Task InTheWorkshopWithItsItemTheRunStartsAtOnce()
    {
        await using var play = new TestPlay();
        var (connection, bot) = await TestRuneTrip.InTheWorkshopAsync(play, bought: 10);
        var run = bot.StartActivity(Activity(play));

        Assert.Equal(TestRuneTrip.BoughtUid, Assert.IsType<ExchangeObjectUseInWorkshopRequest>(await TestWalks.SentAsync(play, connection, 1)).Uid);
        connection.Server(new SmithmagicResultEvent { Result = SmithmagicResult.Success, Details = new SmithmagicDetails { Item = TestRuneTrip.Amulet(20, 20), MagicPool = 0 } });

        Assert.Equal(ActivityOutcome.Done, await TestWalks.AdvanceUntilDoneAsync(play.Time, run.Completion));
        Assert.Single(connection.Sent);
    }

    [Fact]
    public async Task AnItemNoLongerInTheBagsEndsTheRunSayingSoWithNothingSent()
    {
        await using var play = new TestPlay();
        var (connection, bot) = await play.EnterAsync(TestPlay.TreeCell + 14);

        connection.Server(TestRuneTrip.Bags(withAmulet: false, bought: 10));
        await bot.ProcessedAsync();

        var activity = Activity(play);
        var run = bot.StartActivity(activity);

        Assert.Equal(ActivityOutcome.Failed, await TestWalks.AdvanceUntilDoneAsync(play.Time, run.Completion));
        Assert.Empty(connection.Sent);
        Assert.Equal((SmithmagicEnd.Workshop, (WorkshopEnd?)WorkshopEnd.NoItem), (activity.Session.End, activity.Session.WorkshopEnd));
        Assert.Equal("Not started: {0} is no longer in the bags", activity.Report!.Ended!.Format.In(CultureInfo.InvariantCulture));
    }

    [Fact]
    public async Task WithNoWorkshopWithinReachTheRunDoesNotLeaveAndSaysWhy()
    {
        await using var play = new TestPlay();
        var (connection, bot) = await play.EnterAsync(300, TestPlay.HavenBagMapId);

        connection.Server(TestRuneTrip.Bags(withAmulet: true, bought: 10));
        await bot.ProcessedAsync();

        var activity = Activity(play);
        var run = bot.StartActivity(activity);

        Assert.Equal(ActivityOutcome.Failed, await TestWalks.AdvanceUntilDoneAsync(play.Time, run.Completion));
        Assert.Empty(connection.Sent);
        Assert.Equal(WorkshopEnd.NoWorkshop, activity.Session.WorkshopEnd);
        Assert.True(Assert.IsType<ActivityException>(run.Failure).IsFinal);
        Assert.Equal("Not started: no smithmagic workshop for {0} can be reached from here", activity.Report!.Ended!.Format.In(CultureInfo.InvariantCulture));
    }
}
