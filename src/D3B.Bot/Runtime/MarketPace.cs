namespace D3B.Bot.Runtime;

/// <summary>How fast a price trip asks the marketplaces, one request at a time, a choice of the user's (D604).</summary>
public enum MarketPace
{
    /// <summary>The bots' time between two steps, the player's pace measured: the default.</summary>
    Normal,

    /// <summary>Two fifths of it, about twice as fast.</summary>
    Fast,

    /// <summary>A fifth of it, never under the least, about three times as fast.</summary>
    Fastest,
}
