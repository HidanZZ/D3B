using System.Collections.Immutable;
using System.Globalization;
using D3B.Bot.Characters;
using D3B.Bot.Journal;
using D3B.Bot.Runtime;
using D3B.Protocol.Game;
using Microsoft.Extensions.Logging;

namespace D3B.Bot.Groups;

/// <summary>A leader whose party's members each run their own D3B, such as on two PCs, as its profile says (<see cref="GroupMode.Leader"/>, D665).</summary>
/// <remarks>
/// <para>
/// No D3B of the host plays its members: the game alone tells of them. The party gives their ids and names; the map's actors
/// give the characters on the leader's map, which a member leaves as it changes map or starts a fight. Their life and their
/// map elsewhere are told by messages the mapping does not name (the owner's capture of 2026-12-10, 3.8.3.7): the leader
/// waits for each member to be on its map, never for its life.
/// </para>
/// <para>
/// Before an attack and at a dungeon's door, it waits for each member of its party missing from its map, as long as the
/// profile's « Attente du groupe » in one wait, then goes on without it, says so in its journal and the host's log, and waits
/// for it again once it is back on its map, the owner's choice: a member fighting, healing, banking, out of keys or not yet
/// in the dungeon. Zero never waits.
/// </para>
/// <para>
/// The party: a leader in a party another leads leaves it, so that its members' fights are its own; a member's invitation,
/// the follower's knock (<see cref="RemoteFollow"/>), it refuses and answers by inviting it by name, while it leads its party
/// or is in none. A stranger's invitation is answered the same way, which the stranger may refuse.
/// </para>
/// </remarks>
internal sealed class RemoteLead
{
    /// <summary>How long the leader waits, in its placement, for the members it gathered to be in its fight before it says it is ready (D665).</summary>
    public static readonly TimeSpan PlacedWait = TimeSpan.FromSeconds(10);

    private readonly BotActor _bot;
    private readonly GroupDirectory _groups;

    // Only the bot's behaviors, one at a time, read and write them.
    private readonly HashSet<int> _answered = [];
    private readonly HashSet<long> _behind = [];
    private (int Party, DateTimeOffset At)? _left;

    public RemoteLead(BotActor bot, GroupDirectory groups)
    {
        _bot = bot;
        _groups = groups;
    }

    /// <summary>Gets the members on the leader's map as its last wait ended, and that map, which its placement waits for (D665).</summary>
    /// <remarks>Read by the fight's team from the bot's behaviors too.</remarks>
    public (long MapId, ImmutableArray<long> Members)? Gathered { get; private set; }

    private GroupPlay? Play => _bot.Activity?.Activity.GroupPlay is { Mode: GroupMode.Leader } play ? play : null;

    private static string NameOf(CharacterState state, long member)
    {
        return state.Party?.Names.GetValueOrDefault(member) is { Length: > 0 } name ? name : member.ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>Keeps the leader's party: one another leads left, a member's invitation answered with its own.</summary>
    /// <param name="context">The step's behavior context.</param>
    /// <param name="cancellationToken">The step's token.</param>
    /// <returns>A task that completes once sent.</returns>
    public async Task KeepPartyAsync(BotContext context, CancellationToken cancellationToken)
    {
        var state = _bot.State;

        // A master of the host's group keeps its party as the gate does (D471).
        if (Play is null || state.IsFighting || _groups.FollowersOf(_bot.Key).Count > 0)
            return;

        var self = state.Key.CharacterId;

        if (state.Party is { } party && party.LeaderId != self)
        {
            var now = _bot.Time.GetUtcNow();

            if (_left is { } sent && sent.Party == party.Id && now - sent.At < GroupGate.InviteAgainAfter)
                return;

            _left = (party.Id, now);
            GroupLog.Leaving(_bot.Log, self, party.Id);
            await context.SendNowAsync(new PartyLeaveRequest { PartyId = party.Id }, cancellationToken).ConfigureAwait(false);

            return;
        }

        // D3B's own answer is no message its bot sees (D62): the invitation stays in the state, answered once.
        if (state.Invitation is not { FromName.Length: > 0 } knock || !_answered.Add(knock.PartyId))
            return;

        GroupLog.Knocked(_bot.Log, self, knock.FromId, knock.PartyId);
        await context.SendNowAsync(new PartyInvitationRefuseRequest { PartyId = knock.PartyId }, cancellationToken).ConfigureAwait(false);
        await context.SendNowAsync(GroupGate.Invite(knock.FromName), cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Waits until each member of the leader's party is on its map, or missing for the profile's wait.</summary>
    /// <param name="context">The step's behavior context.</param>
    /// <param name="cancellationToken">The step's token.</param>
    /// <returns>A task that completes once the leader goes on.</returns>
    public async Task GatherAsync(BotContext context, CancellationToken cancellationToken)
    {
        Gathered = null;

        if (Play is not { } play || play.Wait <= TimeSpan.Zero)
            return;

        var since = _bot.Time.GetUtcNow();
        List<MissingMember> said = [];

        try
        {
            while (true)
            {
                var state = _bot.State;

                if (state.IsFighting || state.MapId is not { } mapId)
                    return;

                var members = Members(state);

                // A member left behind is waited for again once it is back on the leader's map, or out of its party.
                _behind.RemoveWhere(member => state.Players.ContainsKey(member) || !members.Contains(member));

                var missing = members.Where(member => !state.Players.ContainsKey(member) && !_behind.Contains(member)).ToList();
                var now = _bot.Time.GetUtcNow();

                if (missing.Count > 0 && now - since >= play.Wait)
                {
                    foreach (var member in missing)
                        LeaveBehind(state, member, play.Wait, now);

                    missing.Clear();
                }

                if (missing.Count is 0)
                {
                    Gathered = (mapId, [.. members.Where(state.Players.ContainsKey)]);

                    if (said.Count > 0)
                        GroupLog.Gathered(_bot.Log, _bot.Key.CharacterId);

                    return;
                }

                // The wait is in place before the card says whom it waits for: a clock moved once it says so finds it counting.
                var players = state.Players;
                var party = state.Party;
                var waiting = context.WaitUntilAsync(seen => seen.Players != players || seen.Party != party || seen.IsFighting, since + play.Wait - now, cancellationToken);
                var list = missing.Select(member => new MissingMember(new CharacterKey(0, member), NameOf(state, member), MemberAbsence.Away)).ToList();

                if (!list.SequenceEqual(said))
                {
                    said = list;
                    _bot.WaitFor(list);

                    if (_bot.Log.IsEnabled(LogLevel.Information))
                    {
                        var names = string.Join(", ", missing);

                        GroupLog.Waiting(_bot.Log, _bot.Key.CharacterId, names);
                    }
                }

                await waiting.ConfigureAwait(false);
            }
        }
        finally
        {
            if (said.Count > 0)
                _bot.WaitFor([]);
        }
    }

    // The party's members the leader waits for: neither itself nor a follower of its host's group, which the gate waits for.
    private List<long> Members(CharacterState state)
    {
        if (state.Party is not { } party)
            return [];

        var self = state.Key.CharacterId;
        var hosted = _groups.FollowersOf(_bot.Key).Select(follower => follower.Key.CharacterId).ToHashSet();

        return [.. party.Members.Where(member => member != self && !hosted.Contains(member))];
    }

    private void LeaveBehind(CharacterState state, long member, TimeSpan wait, DateTimeOffset now)
    {
        _behind.Add(member);

        var minutes = (int)wait.TotalMinutes;

        GroupLog.LeftBehindRemote(_bot.Log, _bot.Key.CharacterId, member, minutes);

        var culture = CultureInfo.CurrentUICulture;
        var text = string.Format(culture, GroupTexts.Text("LeftBehindRemote").In(culture), NameOf(state, member), minutes);

        _bot.Journal.Add(new NoteEntry(now, _bot.Activity?.Activity.Name ?? string.Empty, text));
    }
}
