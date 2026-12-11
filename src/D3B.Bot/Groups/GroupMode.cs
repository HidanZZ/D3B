namespace D3B.Bot.Groups;

/// <summary>A profile's part in a party whose members each run their own D3B, such as on two PCs (D665).</summary>
public enum GroupMode
{
    /// <summary>The character plays alone, or in its host's group (D437).</summary>
    Off,

    /// <summary>The character leads: it waits for its party's members on its map before an attack and a dungeon's door, a bounded time.</summary>
    Leader,

    /// <summary>The character follows a leader named by its character's name: it joins its party and its fights, and enters its dungeons behind it with its own key.</summary>
    Follower,
}
