namespace D3B.Bot.Smithmagic;

/// <summary>The strategy stops, fail-closed: the workshop is not in a state it understands (D590).</summary>
/// <param name="Reason">Why, in English, for the journal.</param>
public sealed record StrategyPause(string Reason) : StrategyDecision;
