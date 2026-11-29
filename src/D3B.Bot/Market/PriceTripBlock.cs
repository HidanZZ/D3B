namespace D3B.Bot.Market;

/// <summary>Why a character cannot go and read the runes' prices now (D595).</summary>
public enum PriceTripBlock
{
    /// <summary>No game connection plays the character.</summary>
    Disconnected,

    /// <summary>The character fights.</summary>
    Fighting,

    /// <summary>The player took the character over.</summary>
    TakenOver,

    /// <summary>The bot runs an activity or another behavior, a price trip among them.</summary>
    Busy,

    /// <summary>The pack places no runes' marketplace.</summary>
    NoMarketplace,
}
