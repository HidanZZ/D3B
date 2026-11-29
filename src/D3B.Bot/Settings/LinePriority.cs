namespace D3B.Bot.Settings;

/// <summary>How much an item's line matters to smithmagic, as the player ranks it (D590): A first, D not raised at all.</summary>
public enum LinePriority
{
    /// <summary>The first rank.</summary>
    A,

    /// <summary>The second rank.</summary>
    B,

    /// <summary>The third rank.</summary>
    C,

    /// <summary>A line no rune raises: kept as it is, its runes never chosen to raise it.</summary>
    D,
}
