namespace D3B.Bot.Smithmagic;

/// <summary>What the strategy decides from a snapshot: a rune to apply (<see cref="StrategyAction"/>), done (<see cref="StrategyDone"/>) or a pause (<see cref="StrategyPause"/>) (D615).</summary>
public abstract record StrategyDecision;
