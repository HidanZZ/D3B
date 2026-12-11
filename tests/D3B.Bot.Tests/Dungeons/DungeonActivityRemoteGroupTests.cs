using D3B.Bot.Characters;
using D3B.Bot.Dungeons;
using D3B.Bot.Groups;
using D3B.Bot.Journal;
using D3B.Bot.Runtime;
using D3B.Bot.Tests.Groups;
using D3B.Bot.Tests.Runtime;
using D3B.Protocol.Game;

namespace D3B.Bot.Tests.Dungeons;

/// <summary>A dungeon run by a party whose members each run their own D3B, such as on two PCs (D665): each enters with its own key.</summary>
public sealed class DungeonActivityRemoteGroupTests : IAsyncDisposable
{
    private const long OtherId = 90_001;
    private const int KeeperQuestion = 13_769;

    private readonly TestPlay _play = new();

    public ValueTask DisposeAsync()
    {
        return _play.DisposeAsync();
    }

    private static PartyJoinEvent Party(long leaderId, params (long Id, string Name)[] members)
    {
        var joined = new PartyJoinEvent { PartyId = TestGroup.PartyId, Type = PartyType.Classical, LeaderId = leaderId };

        joined.Members.AddRange(members.Select(member => new Character { Id = member.Id, Basics = new CharacterBasics { Name = member.Name } }));

        return joined;
    }

    private static MapActorShownEvent Shown(long id, string name, int cell)
    {
        return new MapActorShownEvent
        {
            Actors =
            {
                new Actor
                {
                    Id = id,
                    Disposition = new ActorDisposition { CellId = cell },
                    Information = new ActorInformation { Roleplay = new RoleplayActor { Named = new NamedActor { Name = name } } },
                },
            },
        };
    }

    private static InventoryContentEvent Key()
    {
        return new InventoryContentEvent { Objects = { new InventoryObject { Item = new ObjectItem { Uid = 12, ItemId = TestPlay.DungeonKeyId, Quantity = 1 }, Position = InventoryItem.NotWorn } } };
    }

    private static NpcDialogQuestionEvent Question(int messageId, params int[] replies)
    {
        var question = new NpcDialogQuestionEvent { MessageId = messageId };

        foreach (var reply in replies)
            question.Replies.Add(new NpcReply { ReplyId = reply });

        return question;
    }

    private DungeonActivity Dungeon(GroupMode mode, string leader = "", int wait = 5)
    {
        return new DungeonActivity(
            new DungeonSettings { Dungeons = [TestPlay.DungeonId], Exit = DungeonExit.BeforeBoss, RestartAfterFailure = false, Group = mode, Leader = leader, GroupWait = wait },
            _play.Tables);
    }

    private async Task<(TestConnection Connection, BotActor Bot)> LeaderAtTheDoorAsync()
    {
        var (connection, bot) = await _play.EnterAsync(300, TestPlay.InsideMapId);

        connection.Server(Key());
        connection.Server(Party(TestPlay.CharacterId, (TestPlay.CharacterId, "Character"), (OtherId, "Friend")));
        await bot.ProcessedAsync();

        return (connection, bot);
    }

    [Fact]
    public async Task ALeaderWaitsAtTheDoorForItsMemberAndEntersOnceItIsThere()
    {
        var (connection, bot) = await LeaderAtTheDoorAsync();
        var run = bot.StartActivity(Dungeon(GroupMode.Leader));

        await TestGroup.UntilAsync(_play, () => bot.WaitingFor.Count > 0, "the leader waiting at the door");
        await TestGroup.SettleAsync(bot);

        Assert.Empty(connection.Sent);

        connection.Server(Shown(OtherId, "Friend", 301));

        Assert.Equal(new NpcActionRequest { Action = 3, MapId = TestPlay.InsideMapId, NpcActorId = TestPlay.WayActorId }, await TestGroup.SentAsync(_play, connection, 1));
        run.Stop();
    }

    [Fact]
    public async Task ALeaderWhoseMemberNeverComesToTheDoorSuchAsOneWithoutAKeyEntersAloneOnceItsProfilesWaitIsOver()
    {
        var (connection, bot) = await LeaderAtTheDoorAsync();
        var started = _play.Time.GetUtcNow();
        var run = bot.StartActivity(Dungeon(GroupMode.Leader, wait: 3));

        await TestGroup.UntilAsync(_play, () => bot.WaitingFor.Count > 0, "the leader waiting at the door");
        _play.Time.Advance(started + TimeSpan.FromMinutes(3) - TimeSpan.FromSeconds(1) - _play.Time.GetUtcNow());
        await TestGroup.SettleAsync(bot);

        Assert.Empty(connection.Sent);

        Assert.Equal(new NpcActionRequest { Action = 3, MapId = TestPlay.InsideMapId, NpcActorId = TestPlay.WayActorId }, await TestGroup.SentAsync(_play, connection, 1));
        Assert.True(_play.Time.GetUtcNow() - started >= TimeSpan.FromMinutes(3));
        Assert.Contains(bot.Journal.All(), entry => entry is NoteEntry { Text: "Goes on without Friend, missing for 3 min; waits for it again once it is back" });
        run.Stop();
    }

    [Fact]
    public async Task AFollowerLeavesTheRoomByTheButtonOnceItsLeaderLeftItThenEntersBehindItWithItsOwnKey()
    {
        // The owner's choice (D665): with « Avant le boss » or « Après la salle N » each member leaves by the button itself, the
        // follower walks to the keeper after its leader and enters with its own key.
        var (connection, bot) = await _play.EnterAsync(300, TestPlay.OtherInsideMapId);

        connection.Server(Key());
        connection.Server(Party(OtherId, (OtherId, "Chief"), (TestPlay.CharacterId, "Character")));
        connection.Server(Shown(OtherId, "Chief", 301));
        await bot.ProcessedAsync();

        var run = bot.StartActivity(Dungeon(GroupMode.Follower, "Chief"));

        Assert.Equal(new PartyAutoOptionOneOnRequest(), await TestGroup.SentAsync(_play, connection, 1));
        Assert.Equal(new PartyAutoOptionTwoOnRequest(), await TestGroup.SentAsync(_play, connection, 2));

        // The leader leaves by the button: gone from the room, as the server's map change takes it away.
        await TestGroup.SettleAsync(bot);
        connection.Server(new MapActorRemovedEvent { ActorId = OtherId });

        Assert.Equal(new DungeonExitRequest(), await TestGroup.SentAsync(_play, connection, 3));

        // Measured (D645): the server puts the character at the keeper's; its leader is there, then enters.
        TestGroup.Arrive(connection, TestPlay.CharacterId, TestPlay.InsideMapId, 300);
        await TestGroup.SettleAsync(bot);
        connection.Server(Shown(OtherId, "Chief", 301));
        await TestGroup.SettleAsync(bot);
        _play.Time.Advance(TimeSpan.FromSeconds(30));
        await TestGroup.SettleAsync(bot);

        Assert.Equal(3, connection.Sent.Count);
        Assert.Equal("Waits at the door for Chief", TestGroup.Say(run.Activity.Report?.Doing));

        connection.Server(new MapActorRemovedEvent { ActorId = OtherId });

        Assert.Equal(new NpcActionRequest { Action = 3, MapId = TestPlay.InsideMapId, NpcActorId = TestPlay.WayActorId }, await TestGroup.SentAsync(_play, connection, 4));
        connection.Server(new NpcDialogCreationEvent { MapId = TestPlay.InsideMapId, NpcActorId = TestPlay.WayActorId });
        connection.Server(Question(KeeperQuestion, TestPlay.KeyReplyId, TestPlay.StayReplyId));

        Assert.Equal(new NpcDialogReplyRequest { ReplyId = TestPlay.KeyReplyId }, await TestGroup.SentAsync(_play, connection, 5));
        Assert.Contains(bot.Journal.All(), entry => entry is NoteEntry { Text: "Leaves the dungeon behind Chief" });
        run.Stop();
    }
}
