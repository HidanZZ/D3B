namespace D3B.Bot.Smithmagic;

/// <summary>Why a restock ended the run (D619).</summary>
public enum RestockEnd
{
    /// <summary>The workshop's element is not on the map: the run could not come back to it, so it did not leave.</summary>
    NoWorkshop,

    /// <summary>No runes' marketplace is known, or none can be reached from the workshop.</summary>
    NoMarketplace,

    /// <summary>The item did not come back out of the workshop.</summary>
    NotLeft,

    /// <summary>A journey failed on the way.</summary>
    Travel,

    /// <summary>The marketplace did not open to buy runes.</summary>
    NotOpened,

    /// <summary>The marketplace closed, or stopped answering, during the purchases.</summary>
    Closed,

    /// <summary>The workshop did not open again, or did not take the item back.</summary>
    NotBack,

    /// <summary>The rune lacking has no known price to cap it.</summary>
    NoPrice,

    /// <summary>Nobody sells the rune lacking.</summary>
    NoOffer,

    /// <summary>The rune lacking costs more than its cap.</summary>
    TooExpensive,

    /// <summary>The server refused to sell the rune lacking.</summary>
    Refused,

    /// <summary>The character carries too few kamas.</summary>
    NotEnoughKamas,

    /// <summary>The character could not carry the runes.</summary>
    PodsFull,

    /// <summary>The run's purchases reached their spending limit.</summary>
    SpendLimit,

    /// <summary>The run reached its kamas budget, its runes and purchases together.</summary>
    KamasBudget,
}
