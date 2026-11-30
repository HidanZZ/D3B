namespace D3B.Bot.Market;

/// <summary>Why a trip of several stops skipped one of its marketplaces, then went on to the next (D599).</summary>
public enum MarketStopEnd
{
    /// <summary>No element of the kind sought offered to open, on the hint's map or one door away, once the bot's answer delay passed.</summary>
    NotFound,

    /// <summary>The marketplace did not open to buy from within the bot's answer delay, or opened as another kind.</summary>
    NotOpened,

    /// <summary>The marketplace closed, or stopped answering, while the character read its prices.</summary>
    Closed,
}
