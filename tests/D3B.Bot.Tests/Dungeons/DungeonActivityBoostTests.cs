using D3B.Bot.Activities;
using D3B.Bot.Characters;
using D3B.Bot.Dungeons;
using D3B.Bot.Journal;
using D3B.Bot.Runtime;
using D3B.Bot.Tests.Movement;
using D3B.Bot.Tests.Runtime;
using D3B.Protocol.Game;

namespace D3B.Bot.Tests.Dungeons;

/// <summary>A dungeon profile's loot consumable, its buff kept up before each room's fight from the server's alterations (D632).</summary>
public sealed class DungeonActivityBoostTests : IAsyncDisposable
{
    private const long GroupId = -3;
    private const int GroupCell = 412;
    private const int BoostUid = 31;

    // The end of the alteration a use granted on 3 December, in milliseconds since 1970: what is left of it, as the server says.
    private const long BoostEnd = 1_796_309_640_000;

    // Measured (D632): the server ends the alteration with information 1665, naming it.
    private const int AlterationEndedTextId = 1_665;

    private readonly TestPlay _play = new();

    public ValueTask DisposeAsync()
    {
        return _play.DisposeAsync();
    }

    private static Actor GroupActor(long actorId, int cell)
    {
        var group = new MonsterGroup { Main = new GroupMonster { MonsterId = TestPlay.LarvaId, Grade = 1, Level = 20 } };

        return new Actor
        {
            Id = actorId,
            Disposition = new ActorDisposition { CellId = cell },
            Information = new ActorInformation { Roleplay = new RoleplayActor { MonsterGroup = new MonsterGroupActor { Monsters = group } } },
        };
    }

    private static AlterationsSnapshotEvent Snapshot(bool boosted)
    {
        var snapshot = new AlterationsSnapshotEvent { Alterations = { new RoleplayAlteration { AlterationId = 764 } } };

        if (boosted)
            snapshot.Alterations.Add(new RoleplayAlteration { AlterationId = TestPlay.NowelAlteration, Remaining = BoostEnd });

        return snapshot;
    }

    // Measured on the owner's captures (D632): the grant, the stack's last gone and the weight, 61 ms after the use.
    private static void Granted(TestConnection connection)
    {
        connection.Server(new AlterationAddedEvent { Alteration = new RoleplayAlteration { AlterationId = TestPlay.NowelAlteration, Remaining = BoostEnd } });
        connection.Server(new ObjectDeletedEvent { Uid = BoostUid });
        connection.Server(new InventoryWeightEvent { Weight = 300, MaxWeight = 1_000 });
    }

    private static void Won(TestConnection connection)
    {
        connection.Server(new ContextDestroyEvent());
        connection.Server(new ContextCreationEvent { Context = ContextCreationEvent.Types.GameContext.Fight });
        connection.Server(new FightEndEvent { Results = { new FightResult { Fighter = new FightResultFighter { FighterId = TestPlay.CharacterId }, Outcome = FightOutcome.Won } } });
        connection.Server(new ContextDestroyEvent());
        connection.Server(new ContextCreationEvent { Context = ContextCreationEvent.Types.GameContext.Roleplay });
    }

    private static int Notes(BotActor bot)
    {
        return bot.Journal.All().Count(entry => entry is NoteEntry { Text: "29469 is not in the bag: the run goes on without its buff" });
    }

    private async Task<(TestConnection Connection, BotActor Bot)> InARoomAsync(bool boosted, bool carried)
    {
        var (connection, bot) = await _play.EnterAsync(300, TestPlay.OtherInsideMapId);
        var inventory = new InventoryContentEvent();

        if (carried)
            inventory.Objects.Add(new InventoryObject { Item = new ObjectItem { Uid = BoostUid, ItemId = TestPlay.NowelBoostId, Quantity = 1 }, Position = InventoryItem.NotWorn });

        connection.Server(inventory);
        connection.Server(Snapshot(boosted));
        connection.Server(new MapActorShownEvent { Actors = { GroupActor(GroupId, GroupCell) } });
        await bot.ProcessedAsync();

        return (connection, bot);
    }

    private DungeonActivity Boosting()
    {
        return new DungeonActivity(new DungeonSettings { Dungeons = [TestPlay.DungeonId], Consumables = [TestPlay.NowelBoostId], RestartAfterFailure = false }, _play.Tables);
    }

    [Fact]
    public async Task TheBuffMissingAndTheConsumableCarriedItIsUsedBeforeTheRoomsFight()
    {
        var (connection, bot) = await InARoomAsync(boosted: false, carried: true);
        var run = bot.StartActivity(Boosting());

        Assert.Equal(new ObjectUseRequest { Uid = BoostUid }, await TestWalks.SentAsync(_play, connection, 1));
        Granted(connection);

        Assert.Equal(GroupCell, await TestWalks.WalkedAsync(_play, connection, 2));
        Assert.Equal(new AttackMonsterRequest { MonsterGroupId = GroupId }, await connection.SentAsync(3));
        Assert.Single(connection.Sent, message => message is ObjectUseRequest);

        run.Stop();
        Assert.Equal(ActivityOutcome.Stopped, await run.Completion);
    }

    [Fact]
    public async Task TheBuffActiveNoConsumableIsUsed()
    {
        var (connection, bot) = await InARoomAsync(boosted: true, carried: true);
        var run = bot.StartActivity(Boosting());

        Assert.Equal(GroupCell, await TestWalks.WalkedAsync(_play, connection, 1));
        Assert.Equal(new AttackMonsterRequest { MonsterGroupId = GroupId }, await connection.SentAsync(2));
        Assert.DoesNotContain(connection.Sent, message => message is ObjectUseRequest);

        run.Stop();
        Assert.Equal(ActivityOutcome.Stopped, await run.Completion);
    }

    [Fact]
    public async Task TheConsumableMissingTheRunNotesItOnceAndFightsOn()
    {
        var (connection, bot) = await InARoomAsync(boosted: false, carried: false);
        var run = bot.StartActivity(Boosting());

        Assert.Equal(GroupCell, await TestWalks.WalkedAsync(_play, connection, 1));
        Assert.Equal(new AttackMonsterRequest { MonsterGroupId = GroupId }, await connection.SentAsync(2));
        Won(connection);

        // The next room, the buff still missing and nothing to use: its group is attacked, and the journal says it no twice.
        TestWalks.Arrive(connection, TestPlay.NorthMapId, 300);
        connection.Server(new MapActorShownEvent { Actors = { GroupActor(-4, 300) } });

        Assert.Equal(new AttackMonsterRequest { MonsterGroupId = -4 }, await TestWalks.SentAsync(_play, connection, 3));
        Assert.DoesNotContain(connection.Sent, message => message is ObjectUseRequest);
        Assert.Equal(1, Notes(bot));

        run.Stop();
        Assert.Equal(ActivityOutcome.Stopped, await run.Completion);
    }

    [Fact]
    public async Task TheBuffEndingBetweenRoomsTheConsumableIsUsedAgainBeforeTheNextFight()
    {
        var (connection, bot) = await InARoomAsync(boosted: true, carried: true);
        var run = bot.StartActivity(Boosting());

        Assert.Equal(GroupCell, await TestWalks.WalkedAsync(_play, connection, 1));
        Assert.Equal(new AttackMonsterRequest { MonsterGroupId = GroupId }, await connection.SentAsync(2));
        Won(connection);

        // The hour over, the server says the alteration ended, then the next room comes.
        connection.Server(new TextInformationEvent { TextId = AlterationEndedTextId, Type = TextInformationType.Message, Parameters = { "423" } });
        TestWalks.Arrive(connection, TestPlay.NorthMapId, 300);
        connection.Server(new MapActorShownEvent { Actors = { GroupActor(-4, 300) } });

        Assert.Equal(new ObjectUseRequest { Uid = BoostUid }, await TestWalks.SentAsync(_play, connection, 3));
        Granted(connection);
        Assert.Equal(new AttackMonsterRequest { MonsterGroupId = -4 }, await TestWalks.SentAsync(_play, connection, 4));

        run.Stop();
        Assert.Equal(ActivityOutcome.Stopped, await run.Completion);
    }

    [Fact]
    public void TheConsumablesTheProfileKeepsUpStayInTheBagAtTheBank()
    {
        var activity = Boosting();

        Assert.True(activity.Keeps(new InventoryItem(BoostUid, TestPlay.NowelBoostId, 1, InventoryItem.NotWorn)));
    }
}
