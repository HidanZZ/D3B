using D3B.Bot.Activities;
using D3B.Bot.Fighting;
using D3B.Bot.Groups;
using D3B.Bot.Journal;
using D3B.Bot.Runtime;
using D3B.Bot.Tests.Activities;
using D3B.Bot.Tests.Runtime;
using D3B.Protocol.Game;

namespace D3B.Bot.Tests.Groups;

/// <summary>A party whose members each run their own D3B, such as on two PCs (D665): each knows the other from the game alone.</summary>
public sealed class RemoteGroupTests : IAsyncDisposable
{
    private const long OtherId = 90_001;
    private const string OtherName = "Chief";
    private const long GroupId = -3;
    private const int GroupCell = 412;
    private const int Larva = 489;
    private const int FightId = 7;

    private readonly TestPlay _play = new();

    public ValueTask DisposeAsync()
    {
        return _play.DisposeAsync();
    }

    // The party as the server gives it to a member: each with its name (the owner's capture of 2026-12-10).
    private static PartyJoinEvent Party(long leaderId, params (long Id, string Name)[] members)
    {
        var joined = new PartyJoinEvent { PartyId = TestGroup.PartyId, Type = PartyType.Classical, LeaderId = leaderId };

        joined.Members.AddRange(members.Select(member => new Character { Id = member.Id, Basics = new CharacterBasics { Name = member.Name } }));

        return joined;
    }

    // Another player's character coming onto the map, as the server shows it.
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

    private static MapActorShownEvent Larvae()
    {
        return new MapActorShownEvent
        {
            Actors =
            {
                new Actor
                {
                    Id = GroupId,
                    Disposition = new ActorDisposition { CellId = GroupCell },
                    Information = new ActorInformation
                    {
                        Roleplay = new RoleplayActor { MonsterGroup = new MonsterGroupActor { Monsters = new MonsterGroup { Main = new GroupMonster { MonsterId = Larva, Grade = 1, Level = 20 } } } },
                    },
                },
            },
        };
    }

    private static async Task<ActivityOutcome> StopAsync(ActivityRun run)
    {
        run.Stop();

        return await run.Completion;
    }

    // A hunt of the sub-area, or of its one map: a zone gone through waits there for its groups to come back.
    private FightActivity Hunt(GroupMode mode, string leader = "", int wait = 5, bool oneMap = false)
    {
        var settings = new FightSettings { Place = FightPlace.Chosen, SubAreas = [TestPlay.SubAreaId], Heal = false, Group = mode, Leader = leader, GroupWait = wait };

        if (oneMap)
        {
            settings.Place = FightPlace.Zone;
            settings.Zone = "here";
        }

        return new FightActivity(settings, _play.World, _play.Tables, zones: new TestPlaceZones().Add("here", TestPlay.MapId));
    }

    private async Task<(TestConnection Connection, BotActor Bot)> LeaderAsync()
    {
        var (connection, bot) = await _play.EnterAsync(GroupCell);

        connection.Server(Party(TestPlay.CharacterId, (TestPlay.CharacterId, "Character"), (OtherId, "Friend")));
        connection.Server(Larvae());
        await bot.ProcessedAsync();

        return (connection, bot);
    }

    private async Task<(TestConnection Connection, BotActor Bot)> FollowerAsync()
    {
        var (connection, bot) = await _play.EnterAsync(300);

        connection.Server(Party(OtherId, (OtherId, OtherName), (TestPlay.CharacterId, "Character")));
        connection.Server(Larvae());
        connection.Server(Shown(OtherId, OtherName, 301));
        await bot.ProcessedAsync();

        return (connection, bot);
    }

    [Fact]
    public async Task ALeaderWaitsForAMemberMissingFromItsMapThenAttacksAloneOnceItsProfilesWaitIsOver()
    {
        // The owner's rule: the leader waits « Attente du groupe » minutes, then goes on alone until the member is back.
        var (connection, bot) = await LeaderAsync();
        var started = _play.Time.GetUtcNow();
        var run = bot.StartActivity(Hunt(GroupMode.Leader, wait: 2));

        await TestGroup.UntilAsync(_play, () => bot.WaitingFor.Count > 0, "the leader waiting");

        Assert.Equal(new MissingMember(new(0, OtherId), "Friend", MemberAbsence.Away), Assert.Single(bot.WaitingFor));

        _play.Time.Advance(started + TimeSpan.FromMinutes(2) - TimeSpan.FromSeconds(1) - _play.Time.GetUtcNow());
        await TestGroup.SettleAsync(bot);

        Assert.Empty(connection.Sent);

        Assert.Equal(new AttackMonsterRequest { MonsterGroupId = GroupId }, await TestGroup.SentAsync(_play, connection, 1));
        Assert.True(_play.Time.GetUtcNow() - started >= TimeSpan.FromMinutes(2));
        Assert.Empty(bot.WaitingFor);
        Assert.Contains(bot.Journal.All(), entry => entry is NoteEntry { Text: "Goes on without Friend, missing for 2 min; waits for it again once it is back" });
        run.Stop();
    }

    [Fact]
    public async Task ALeaderAttacksAsSoonAsItsMemberComesOntoItsMap()
    {
        var (connection, bot) = await LeaderAsync();
        var run = bot.StartActivity(Hunt(GroupMode.Leader));

        await TestGroup.UntilAsync(_play, () => bot.WaitingFor.Count > 0, "the leader waiting");
        connection.Server(Shown(OtherId, "Friend", 301));

        Assert.Equal(new AttackMonsterRequest { MonsterGroupId = GroupId }, await TestGroup.SentAsync(_play, connection, 1));
        Assert.Empty(bot.WaitingFor);
        run.Stop();
    }

    [Fact]
    public async Task ALeaderWhoseProfileWaitsZeroMinutesNeverWaits()
    {
        var (connection, bot) = await LeaderAsync();
        var run = bot.StartActivity(Hunt(GroupMode.Leader, wait: 0));

        Assert.Equal(new AttackMonsterRequest { MonsterGroupId = GroupId }, await TestGroup.SentAsync(_play, connection, 1));
        run.Stop();
    }

    [Fact]
    public async Task ALeaderAnswersAMembersInvitationByInvitingItIntoItsOwnParty()
    {
        // The follower's knock: the leader refuses it and invites the knocker by its name, so that the party is the leader's.
        var (connection, bot) = await _play.EnterAsync(GroupCell);

        connection.Server(Larvae());
        connection.Server(new PartyInvitationEvent { PartyId = 9, FromId = OtherId, FromName = "Friend", ToId = TestPlay.CharacterId, Type = PartyType.Classical });
        await bot.ProcessedAsync();

        var run = bot.StartActivity(Hunt(GroupMode.Leader));

        Assert.Equal(new PartyInvitationRefuseRequest { PartyId = 9 }, await TestGroup.SentAsync(_play, connection, 1));
        Assert.Equal(GroupGate.Invite("Friend"), await TestGroup.SentAsync(_play, connection, 2));
        Assert.Equal(new AttackMonsterRequest { MonsterGroupId = GroupId }, await TestGroup.SentAsync(_play, connection, 3));
        run.Stop();
    }

    [Fact]
    public async Task AFollowerOutOfAnyPartyAsksItsLeaderForAnInvitationAndAcceptsItsLeadersOne()
    {
        var (connection, bot) = await _play.EnterAsync(300);
        var run = bot.StartActivity(Hunt(GroupMode.Follower, OtherName, oneMap: true));

        Assert.Equal(GroupGate.Invite(OtherName), await TestGroup.SentAsync(_play, connection, 1));

        // The leader's name as the game writes it, whatever the profile's case.
        connection.Server(new PartyInvitationEvent { PartyId = 9, FromId = OtherId, FromName = "chief", ToId = TestPlay.CharacterId, Type = PartyType.Classical });

        Assert.Equal(new PartyInvitationAcceptRequest { PartyId = 9 }, await TestGroup.SentAsync(_play, connection, 2));
        run.Stop();
    }

    [Fact]
    public async Task AFollowerWithItsLeaderTurnsTheGamesOptionsOnFollowsItAttacksNothingAndJoinsItsFightTheServerDidNotJoinItTo()
    {
        var (connection, bot) = await FollowerAsync();

        var run = bot.StartActivity(Hunt(GroupMode.Follower, OtherName));

        Assert.Equal(new PartyAutoOptionOneOnRequest(), await TestGroup.SentAsync(_play, connection, 1));
        Assert.Equal(new PartyAutoOptionTwoOnRequest(), await TestGroup.SentAsync(_play, connection, 2));
        Assert.Equal(new PartyFollowLeaderRequest(), await TestGroup.SentAsync(_play, connection, 3));
        connection.Server(new PartyFollowLeaderResponse { Result = PartyFollowLeaderResponse.Types.Result.Done });

        // The leader attacks on the map: the party tells of its fight (D435), and it leaves the map's characters.
        connection.Server(new PartyMemberInFightEvent { PartyId = TestGroup.PartyId, MemberId = OtherId, FightId = FightId, Map = new MapLocation { MapId = TestPlay.MapId } });
        connection.Server(new MapActorRemovedEvent { ActorId = OtherId });

        Assert.Equal(new FightJoinRequest { FightId = FightId, FighterId = OtherId }, await TestGroup.SentAsync(_play, connection, 4));
        Assert.DoesNotContain(connection.Sent, sent => sent is AttackMonsterRequest);
        run.Stop();
    }

    [Fact]
    public async Task AFollowerTheServerJoinsToItsLeadersZoneFightAsksNothing()
    {
        // Measured (D476): with its options on, the server joins the member within a second.
        var (connection, bot) = await FollowerAsync();
        var run = bot.StartActivity(Hunt(GroupMode.Follower, OtherName));

        await TestGroup.SentAsync(_play, connection, 3);
        connection.Server(new PartyFollowLeaderResponse { Result = PartyFollowLeaderResponse.Types.Result.Done });
        connection.Server(new PartyMemberInFightEvent { PartyId = TestGroup.PartyId, MemberId = OtherId, FightId = FightId, Map = new MapLocation { MapId = TestPlay.MapId } });
        connection.Server(new MapActorRemovedEvent { ActorId = OtherId });
        connection.Server(new ContextCreationEvent { Context = ContextCreationEvent.Types.GameContext.Fight });
        await TestGroup.SettleAsync(bot);
        _play.Time.Advance(TimeSpan.FromSeconds(2));
        await TestGroup.SettleAsync(bot);

        Assert.True(bot.State.IsFighting);
        Assert.DoesNotContain(connection.Sent, sent => sent is FightJoinRequest or AttackMonsterRequest);
        run.Stop();
    }

    [Fact]
    public async Task AFollowerWhoseLeaderIsGoneStopsFollowingAndHuntsAloneUntilItIsBack()
    {
        var (connection, bot) = await FollowerAsync();
        var run = bot.StartActivity(Hunt(GroupMode.Follower, OtherName));

        await TestGroup.SentAsync(_play, connection, 3);
        connection.Server(new PartyFollowLeaderResponse { Result = PartyFollowLeaderResponse.Types.Result.Done });
        connection.Server(new MapActorRemovedEvent { ActorId = OtherId });

        var gone = _play.Time.GetUtcNow();

        Assert.Equal(new PartyStopFollowingRequest(), await TestGroup.SentAsync(_play, connection, 4));
        Assert.True(_play.Time.GetUtcNow() - gone >= RemoteFollow.LeaderGoneAfter);
        connection.Server(new PartyStopFollowingResponse { Result = PartyStopFollowingResponse.Types.Result.Done });

        Assert.Equal(GroupCell, await TestGroup.WalkedAsync(_play, connection, TestPlay.CharacterId, 5));
        Assert.Equal(new AttackMonsterRequest { MonsterGroupId = GroupId }, await TestGroup.SentAsync(_play, connection, 6));
        Assert.Equal(ActivityOutcome.Stopped, await StopAsync(run));
    }
}
