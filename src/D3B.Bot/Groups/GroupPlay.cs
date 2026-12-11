using System.Collections.Immutable;
using D3B.Bot.Characters;

namespace D3B.Bot.Groups;

/// <summary>How an activity plays in a party whose members each run their own D3B, as its profile says (D665).</summary>
/// <param name="Mode">Its part: leader or follower.</param>
/// <param name="Leader">The leader's character name, of a follower; empty of a leader.</param>
/// <param name="Wait">How long a leader waits for a member missing from its map before it goes on without it; zero never waits.</param>
public sealed record GroupPlay(GroupMode Mode, string Leader, TimeSpan Wait)
{
    /// <summary>Gives how a profile plays in a party.</summary>
    /// <param name="mode">The profile's part.</param>
    /// <param name="leader">The leader's character name, of a follower.</param>
    /// <param name="waitMinutes">The minutes a leader waits for a member; zero never waits.</param>
    /// <returns>The play, or <see langword="null"/> when the mode is off, or a follower names no leader.</returns>
    public static GroupPlay? Of(GroupMode mode, string? leader, int waitMinutes)
    {
        var name = leader?.Trim() ?? string.Empty;

        return mode switch
        {
            GroupMode.Leader => new GroupPlay(mode, string.Empty, TimeSpan.FromMinutes(Math.Max(waitMinutes, 0))),
            GroupMode.Follower when name.Length > 0 => new GroupPlay(mode, name, TimeSpan.FromMinutes(Math.Max(waitMinutes, 0))),
            _ => null,
        };
    }

    /// <summary>Gives the leader's character id, as the character knows it: by its name in its party, else on its map.</summary>
    /// <param name="state">The character's state.</param>
    /// <returns>The id, or <see langword="null"/> when the character sees no character of that name.</returns>
    public long? LeaderIn(CharacterState state)
    {
        ArgumentNullException.ThrowIfNull(state);

        if (Leader.Length is 0)
            return null;

        foreach (var (id, name) in state.Party?.Names ?? ImmutableSortedDictionary<long, string>.Empty)
        {
            if (Named(name))
                return id;
        }

        foreach (var (id, name) in state.Players)
        {
            if (Named(name))
                return id;
        }

        return null;
    }

    private bool Named(string name)
    {
        return string.Equals(name, Leader, StringComparison.OrdinalIgnoreCase);
    }
}
