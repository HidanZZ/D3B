namespace D3B.Bot.Smithmagic;

/// <summary>The strategy stops, fail-closed: the workshop is not in a state it understands (D603).</summary>
/// <param name="Reason">Why, in English, for the journal.</param>
public sealed record StrategyPause(string Reason) : StrategyDecision
{
    /// <summary>Gets the rune the strategy chose and the bags hold none of, when that is why it stops (D607).</summary>
    public int? MissingRune { get; init; }
}
