namespace D3B.Bot.Smithmagic;

/// <summary>Where the walk to a smithmagic workshop stands, before a run started from a saved setup (D609).</summary>
public enum WorkshopPhase
{
    /// <summary>The character goes to the nearest workshop for its item.</summary>
    Travelling,

    /// <summary>The character opens the workshop and puts the item in.</summary>
    PuttingIn,
}
