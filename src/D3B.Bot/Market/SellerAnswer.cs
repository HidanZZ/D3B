namespace D3B.Bot.Market;

/// <summary>What the server answered a seller's request in the marketplace's sell tab (D687).</summary>
public enum SellerAnswer
{
    /// <summary>Done as asked.</summary>
    Done,

    /// <summary>Refused, or answered other than asked.</summary>
    Refused,

    /// <summary>Not answered within the bot's answer delay.</summary>
    NoAnswer,

    /// <summary>The marketplace closed or left its sell tab first.</summary>
    Closed,
}
