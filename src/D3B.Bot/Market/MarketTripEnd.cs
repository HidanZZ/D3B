namespace D3B.Bot.Market;

/// <summary>Why a trip to a marketplace ended before it was back where it started (D608, D610); a trip of several stops skips a marketplace that fails instead (<see cref="MarketStopEnd"/>, D612).</summary>
public enum MarketTripEnd
{
    /// <summary>The workshop's element is not on the map: the trip could not come back to it, so it did not leave.</summary>
    NoWorkshop,

    /// <summary>No marketplace of the kinds sought is known, or none can be reached from where the character stands: it did not leave.</summary>
    NoMarketplace,

    /// <summary>The character did not leave the workshop or dialog it was in, or the item did not come back out of the workshop; or, on a trip of several stops, a marketplace it skipped.</summary>
    NotLeft,

    /// <summary>A journey failed on the way.</summary>
    Travel,

    /// <summary>The runes' marketplace was not found on its hint's map nor one door away, or did not open to buy from, or not as the kind sought.</summary>
    NotOpened,

    /// <summary>The marketplace closed, or stopped answering, while the character was at it.</summary>
    Closed,

    /// <summary>The character did not come back where it started, or the workshop did not open again or take the item back.</summary>
    NotBack,

    /// <summary>The bot could not start the trip: it is not connected, fights, was taken over, or runs an activity or another behavior.</summary>
    Busy,

    /// <summary>A fight, the player or the connection closing interrupted the trip on the way.</summary>
    Interrupted,
}
