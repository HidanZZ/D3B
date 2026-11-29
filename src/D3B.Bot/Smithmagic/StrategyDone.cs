namespace D3B.Bot.Smithmagic;

/// <summary>The strategy has nothing more to do.</summary>
/// <param name="Reason">Why, in English, for the journal.</param>
public sealed record StrategyDone(string Reason = "Every requested natural floor is satisfied.") : StrategyDecision;
