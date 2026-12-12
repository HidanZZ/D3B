namespace D3B.Engine.Brisage;

/// <summary>What breaking an item earns against what it cost.</summary>
/// <param name="Profit">The revenue less the cost.</param>
/// <param name="Roi">The profit over the cost, in percent; none for a cost of 0.</param>
/// <param name="BreakEvenCoefficient">The coefficient at which the revenue equals the cost, in percent; none for a revenue of 0.</param>
public readonly record struct BrisageProfit(long Profit, double? Roi, double? BreakEvenCoefficient);
