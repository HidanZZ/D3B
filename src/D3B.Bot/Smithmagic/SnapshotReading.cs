namespace D3B.Bot.Smithmagic;

/// <summary>What reading the workshop gave: a snapshot, or the pause that stops the strategy (D615).</summary>
/// <param name="Snapshot">The snapshot, when the workshop reads.</param>
/// <param name="Pause">Why it does not, otherwise.</param>
public sealed record SnapshotReading(StrategySnapshot? Snapshot, StrategyPause? Pause);
