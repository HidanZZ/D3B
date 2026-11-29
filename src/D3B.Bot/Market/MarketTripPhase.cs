namespace D3B.Bot.Market;

/// <summary>Where a trip to the runes' marketplace stands (D594, D595).</summary>
public enum MarketTripPhase
{
    /// <summary>The character leaves the workshop, its item back in the bags, or the dialog it was in.</summary>
    Leaving,

    /// <summary>The character goes to the runes' marketplace.</summary>
    Travelling,

    /// <summary>The character buys runes: a restock's trip only.</summary>
    Buying,

    /// <summary>The character reads the runes' prices, one at a time.</summary>
    Reading,

    /// <summary>The character comes back to where it started, and puts the item in the workshop again if it took one out.</summary>
    Returning,
}
