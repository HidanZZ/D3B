namespace D3B.Bot.Smithmagic;

/// <summary>How a restock caps the price of one rune (D594).</summary>
public enum RestockPrice
{
    /// <summary>The rune's price known before the trip, plus a margin: a rune of no known price is not bought.</summary>
    Auto,

    /// <summary>A price of one the player set for each rune: a rune with none is not bought.</summary>
    Fixed,
}
