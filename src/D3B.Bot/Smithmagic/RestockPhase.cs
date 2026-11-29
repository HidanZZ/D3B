namespace D3B.Bot.Smithmagic;

/// <summary>Where a restock's trip stands (D594).</summary>
public enum RestockPhase
{
    /// <summary>The item is taken back out of the workshop.</summary>
    Leaving,

    /// <summary>The character goes to the runes' marketplace.</summary>
    Travelling,

    /// <summary>The character buys runes.</summary>
    Buying,

    /// <summary>The character comes back to the workshop and puts the item in again.</summary>
    Returning,
}
