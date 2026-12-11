using D3B.Bot.Characters;
using D3B.Bot.Localization;
using D3B.Bot.Movement;
using D3B.Bot.Runtime;
using D3B.Protocol.Game;

namespace D3B.Bot.Groups;

/// <summary>A follower of a leader whose D3B runs apart, such as on another PC, as its profile says (<see cref="GroupMode.Follower"/>, D665): the part of its activity's steps that keeps it with its leader.</summary>
/// <remarks>
/// <para>
/// No D3B of the host plays its leader: the game alone tells of it. Its id and name come with the party, and the map's
/// actors say whether it is on the follower's map; a fight of its on that map the party's word tells (D435), and the server
/// joins a member whose options are on, or tells nothing (D476, D594).
/// </para>
/// <para>
/// The party: the follower accepts its leader's invitation, named by its character's name, leaving a party another leads
/// first. Out of any party, it knocks: it invites its leader every minute, and the leader's D3B answers with its own
/// invitation (<see cref="RemoteLead"/>). In its leader's party it turns the game's options on once a party and a
/// connection, so that the server joins it to its leader's fights and readies it (D476, D477), and asks to join a fight told
/// on its map the server did not join it to within a second.
/// </para>
/// <para>
/// In a hunt it asks to follow its leader once on its map, so that the game takes it along (D476), and attacks nothing while
/// its leader is with it or the game follows. Its leader gone for a while, it stops following and hunts its own zone alone
/// until its leader shows on its map again. In a dungeon it follows by the game nowhere: it goes to the door and enters with
/// its own key behind its leader, and leaves by the game's button once its leader left the room (<c>DungeonActivity</c>).
/// </para>
/// </remarks>
internal sealed class RemoteFollow
{
    /// <summary>How long a follower out of any party waits before it invites its leader again (D665).</summary>
    public static readonly TimeSpan KnockAgainAfter = TimeSpan.FromMinutes(1);

    /// <summary>How long a follower on its leader's map and not following waits before it asks to follow again (D476).</summary>
    public static readonly TimeSpan FollowAgainAfter = TimeSpan.FromSeconds(30);

    /// <summary>How long a follower waits for the server to join it to its leader's fight before it asks to (D476).</summary>
    public static readonly TimeSpan GameJoin = TimeSpan.FromSeconds(1);

    /// <summary>How long the leader is missing from the follower's map before the follower takes it for gone: it stops following, or leaves the dungeon's room (D665).</summary>
    public static readonly TimeSpan LeaderGoneAfter = TimeSpan.FromSeconds(20);

    /// <summary>How long the leader may be missing from the follower's map while the party told of its fight there, which takes it off the map, before the follower takes it for gone (D665).</summary>
    public static readonly TimeSpan LeaderFightsFor = TimeSpan.FromMinutes(10);

    /// <summary>The longest a follower's wait with its leader lasts before it looks at its state again.</summary>
    public static readonly TimeSpan LookAgainAfter = TimeSpan.FromSeconds(10);

    private readonly GroupPlay _play;
    private readonly bool _followsByTheGame;

    // Only the activity's steps, one at a time, read and write them.
    private DateTimeOffset? _knocked;
    private (int Party, DateTimeOffset At)? _left;
    private int? _accepted;
    private (string? Connection, int Party)? _options;
    private DateTimeOffset? _followAsked;
    private (string? Connection, int Fight)? _joined;
    private int? _travelled;
    private (long Map, DateTimeOffset At)? _arrived;
    private (long Map, DateTimeOffset At)? _seen;
    private (long Map, DateTimeOffset At)? _leaderLeft;

    /// <summary>Initializes a new instance of the <see cref="RemoteFollow"/> class.</summary>
    /// <param name="play">The profile's play: the leader's name.</param>
    /// <param name="followsByTheGame">Whether the follower asks to follow its leader, as in a hunt; not in a dungeon, whose way it goes by itself.</param>
    public RemoteFollow(GroupPlay play, bool followsByTheGame)
    {
        _play = play;
        _followsByTheGame = followsByTheGame;
    }

    /// <summary>Gets the leader's character name as a text's value.</summary>
    public GameTextValue Leader => GameTextValue.Of(_play.Leader);

    /// <summary>Gets the leader's character name, as the profile gives it.</summary>
    public string LeaderName => _play.Leader;

    /// <summary>Tells whether the leader is on the character's map.</summary>
    /// <param name="state">The character's state.</param>
    /// <returns>Whether it is.</returns>
    public bool WithLeader(CharacterState state)
    {
        return _play.LeaderIn(state) is { } leader && state.Players.ContainsKey(leader);
    }

    /// <summary>Gives how long the leader is missing from the map the character is on: since the character came onto it, or since the leader left it.</summary>
    /// <param name="state">The character's state.</param>
    /// <param name="now">The time now.</param>
    /// <returns>Zero when the leader is there.</returns>
    public TimeSpan Away(CharacterState state, DateTimeOffset now)
    {
        Observe(state, now);

        if (WithLeader(state) || _arrived is not { } arrived)
            return TimeSpan.Zero;

        var since = _seen is { } seen && seen.Map == arrived.Map && seen.At > arrived.At ? seen.At : arrived.At;

        return now - since;
    }

    /// <summary>Tells whether the leader left the map the character is on for good: missing for a while, a long one while the party told of its fight there.</summary>
    /// <param name="state">The character's state.</param>
    /// <param name="now">The time now.</param>
    /// <returns>Whether it is gone.</returns>
    public bool Gone(CharacterState state, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(state);

        var fighting = state.PartyFight is { } fight && fight.MapId == state.MapId && fight.MemberId == _play.LeaderIn(state);

        return Away(state, now) >= (fighting ? LeaderFightsFor : LeaderGoneAfter);
    }

    /// <summary>Tells whether the leader left a map the character was on with it within a while, such as the door of a dungeon it entered.</summary>
    /// <param name="mapId">The map.</param>
    /// <param name="now">The time now.</param>
    /// <returns>Whether it did.</returns>
    public bool LeftLately(long mapId, DateTimeOffset now)
    {
        var within = _play.Wait > TimeSpan.FromMinutes(1) ? _play.Wait : TimeSpan.FromMinutes(1);

        return _leaderLeft is { } left && left.Map == mapId && now - left.At <= within;
    }

    /// <summary>Keeps the follower in its leader's party with the game's options on, and joins its leader's fight on its map.</summary>
    /// <param name="context">The step's behavior context.</param>
    /// <param name="publish">Says what the follower does.</param>
    /// <param name="cancellationToken">The step's token.</param>
    /// <returns>Whether it sent something: the step is over, and the next looks at the state again.</returns>
    public async Task<bool> KeepUpAsync(BotContext context, Action<GameText> publish, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(publish);

        var state = context.State;
        var now = context.Time.GetUtcNow();
        var self = state.Key.CharacterId;

        Observe(state, now);

        if (state.IsFighting)
            return false;

        var party = state.Party;
        var leader = _play.LeaderIn(state);

        // The leader's invitation, a party another leads left first (D431).
        if (state.Invitation is { } invitation && party?.Id != invitation.PartyId && _accepted != invitation.PartyId
            && string.Equals(invitation.FromName, _play.Leader, StringComparison.OrdinalIgnoreCase))
        {
            if (party is not null)
                return await LeaveAsync(context, party, now, cancellationToken).ConfigureAwait(false);

            _accepted = invitation.PartyId;
            publish(GameText.Of(GroupTexts.Text("DoingParty"), Leader));
            GroupLog.Accepting(context.Log, self, invitation.PartyId);

            // Measured (D437): the client answers after the invitation is shown.
            await Task.Delay(context.Delays.Display, context.Time, cancellationToken).ConfigureAwait(false);
            await context.SendAsync(new PartyInvitationAcceptRequest { PartyId = invitation.PartyId }, cancellationToken).ConfigureAwait(false);
            await context.WaitUntilAsync(seen => seen.Party?.Id == invitation.PartyId, context.Delays.Answer, cancellationToken).ConfigureAwait(false);

            return true;
        }

        // A party its leader does not lead: but the one the follower's own knock made, which holds it alone meanwhile.
        if (party is not null && (leader is not { } led || party.LeaderId != led) && !(party.LeaderId == self && party.Members.Length < 2))
            return await LeaveAsync(context, party, now, cancellationToken).ConfigureAwait(false);

        if (party is null)
            return await KnockAsync(context, publish, now, cancellationToken).ConfigureAwait(false);

        if (leader is not { } leaderId || party.LeaderId != leaderId)
            return false;

        // Measured (D437): the client turns both options on 3 to 22 ms after the party's join.
        if (_options != (context.Actor.ConnectionId, party.Id))
        {
            _options = (context.Actor.ConnectionId, party.Id);
            GroupLog.OptionsOn(context.Log, self, party.Id);
            await context.SendAsync(new PartyAutoOptionOneOnRequest(), cancellationToken).ConfigureAwait(false);
            await context.SendAsync(new PartyAutoOptionTwoOnRequest(), cancellationToken).ConfigureAwait(false);

            return true;
        }

        return await JoinAsync(context, publish, leaderId, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Keeps a hunting follower with its leader: on its map, following it by the game and attacking nothing; its leader's fight told elsewhere, going there.</summary>
    /// <param name="context">The step's behavior context.</param>
    /// <param name="publish">Says what the follower does.</param>
    /// <param name="useTeleports">Whether the way to its leader's fight may teleport.</param>
    /// <param name="cancellationToken">The step's token.</param>
    /// <returns>Whether the step is over; else the follower hunts alone.</returns>
    public async Task<bool> StayAsync(BotContext context, Action<GameText> publish, bool useTeleports, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(publish);

        var state = context.State;
        var now = context.Time.GetUtcNow();
        var leader = _play.LeaderIn(state);

        if (WithLeader(state))
        {
            if (_followsByTheGame && state.Party is { FollowsLeader: false } party && party.LeaderId == leader && _options == (context.Actor.ConnectionId, party.Id)
                && (_followAsked is not { } asked || now - asked >= FollowAgainAfter))
            {
                _followAsked = now;
                GroupLog.FollowingLeader(context.Log, state.Key.CharacterId, party.Id);
                await context.SendAsync(new PartyFollowLeaderRequest(), cancellationToken).ConfigureAwait(false);
                await context.WaitUntilAsync(seen => seen.Party is not { FollowsLeader: false }, context.Delays.Answer, cancellationToken).ConfigureAwait(false);

                return true;
            }

            publish(GameText.Of(GroupTexts.Text("DoingWithLeader"), Leader));
            await WaitAsync(context, cancellationToken).ConfigureAwait(false);

            return true;
        }

        // Measured (D476): the game takes a follower to its leader's new map within a second.
        if (state.Party is { FollowsLeader: true } following)
        {
            if (Away(state, now) < LeaderGoneAfter)
            {
                publish(GameText.Of(GroupTexts.Text("DoingFollows"), Leader));
                await WaitAsync(context, cancellationToken).ConfigureAwait(false);

                return true;
            }

            // Gone: the game's walks behind it and the hunt's own would race (D456).
            GroupLog.StoppingFollowing(context.Log, state.Key.CharacterId, following.Id);
            await context.SendAsync(new PartyStopFollowingRequest(), cancellationToken).ConfigureAwait(false);
            await context.WaitUntilAsync(seen => seen.Party is not { FollowsLeader: true }, context.Delays.Answer, cancellationToken).ConfigureAwait(false);

            return true;
        }

        // Its leader's fight told on another map, which no capture measured (D435 told it on the fight's map): it goes there.
        if (state.PartyFight is { } fight && fight.MemberId == leader && fight.MapId != state.MapId && _travelled != fight.FightId)
        {
            _travelled = fight.FightId;
            publish(GameText.Of(GroupTexts.Text("DoingToLeader"), Leader));
            await context.TravelAsync(new HashSet<long> { fight.MapId }, WithLeader, useTeleports, cancellationToken).ConfigureAwait(false);

            return true;
        }

        publish(GameText.Of(GroupTexts.Text("DoingAlone"), Leader));

        return false;
    }

    /// <summary>Waits until the leader comes or goes, a fight starts or the party's word changes, a while at most.</summary>
    /// <param name="context">The step's behavior context.</param>
    /// <param name="cancellationToken">The step's token.</param>
    /// <returns>A task that completes once something changed, or the while is over.</returns>
    public async Task WaitAsync(BotContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);

        var state = context.State;
        var with = WithLeader(state);

        await context.WaitUntilAsync(
            seen => WithLeader(seen) != with || seen.IsFighting || seen.PartyFight != state.PartyFight || seen.Party != state.Party || seen.Invitation != state.Invitation || seen.MapId != state.MapId,
            LookAgainAfter,
            cancellationToken).ConfigureAwait(false);

        Observe(context.State, context.Time.GetUtcNow());
    }

    // What the follower saw of its leader on its map: when it came onto the map, when it last saw its leader there, and when its
    // leader left a map it was on with it.
    private void Observe(CharacterState state, DateTimeOffset now)
    {
        if (state.MapId is not { } mapId)
            return;

        if (_arrived?.Map != mapId)
            _arrived = (mapId, now);

        if (WithLeader(state))
        {
            _seen = (mapId, now);

            return;
        }

        if (_seen is { } seen && seen.Map == mapId && (_leaderLeft is not { } left || left.Map != mapId || left.At < seen.At))
            _leaderLeft = (mapId, now);
    }

    private async Task<bool> LeaveAsync(BotContext context, CharacterParty party, DateTimeOffset now, CancellationToken cancellationToken)
    {
        if (_left is { } sent && sent.Party == party.Id && now - sent.At < GroupGate.InviteAgainAfter)
            return false;

        _left = (party.Id, now);
        GroupLog.Leaving(context.Log, context.State.Key.CharacterId, party.Id);
        await context.SendAsync(new PartyLeaveRequest { PartyId = party.Id }, cancellationToken).ConfigureAwait(false);
        await context.WaitUntilAsync(seen => seen.Party?.Id != party.Id, context.Delays.Answer, cancellationToken).ConfigureAwait(false);

        return true;
    }

    private async Task<bool> KnockAsync(BotContext context, Action<GameText> publish, DateTimeOffset now, CancellationToken cancellationToken)
    {
        if (_knocked is { } knocked && now - knocked < KnockAgainAfter)
            return false;

        _knocked = now;
        publish(GameText.Of(GroupTexts.Text("DoingKnocks"), Leader));
        GroupLog.Knocking(context.Log, context.State.Key.CharacterId, _play.Leader);
        await context.SendAsync(GroupGate.Invite(_play.Leader), cancellationToken).ConfigureAwait(false);

        return true;
    }

    // Its leader's fight on its map, told by the party (D435), which the server did not join it to: measured (D476), the
    // server joins a member whose options are on within a second, and tells nothing then (D594). Once a fight and a connection.
    private async Task<bool> JoinAsync(BotContext context, Action<GameText> publish, long leader, CancellationToken cancellationToken)
    {
        var state = context.State;

        if (state.PartyFight is not { } fight || fight.MemberId != leader || fight.MapId != state.MapId || _joined == (context.Actor.ConnectionId, fight.FightId))
            return false;

        _joined = (context.Actor.ConnectionId, fight.FightId);

        if (await context.WaitUntilAsync(seen => seen.IsFighting, GameJoin, cancellationToken).ConfigureAwait(false))
            return true;

        // Measured (D448): the server answers nothing to the join of a character whose walk it holds; a step aside lets it go.
        if (context.State.IsWalkHeld)
            await context.ReleaseHeldWalkAsync(cancellationToken).ConfigureAwait(false);

        context.Actor.Team?.JoinedByRequest();
        publish(GameText.Of(GroupTexts.Text("DoingJoinsFight"), Leader));
        GroupLog.JoiningFight(context.Log, state.Key.CharacterId, leader, fight.FightId);
        await context.SendAsync(new FightJoinRequest { FightId = fight.FightId, FighterId = leader }, cancellationToken).ConfigureAwait(false);
        await context.WaitUntilAsync(seen => seen.IsFighting, context.Delays.Answer, cancellationToken).ConfigureAwait(false);

        return true;
    }
}
