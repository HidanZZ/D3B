namespace D3B.Engine.Brisage;

/// <summary>An item to break: what crafting it costs, what buying it costs, and what breaking it brings (D686).</summary>
/// <remarks>Ported from the earlier tool's <c>BatchBrisageRow</c>: the item is got the cheaper way, crafted or bought.</remarks>
/// <param name="CraftCost">What crafting it costs, unknown while an ingredient lacks a price.</param>
/// <param name="ItemPrice">What buying it costs, unknown without a price.</param>
/// <param name="Revenue">What breaking it brings at its best.</param>
/// <param name="Coefficient">Its coefficient, in percent.</param>
public sealed record BrisageDeal(long? CraftCost, long? ItemPrice, long? Revenue, double? Coefficient)
{
    /// <summary>Gets the cheaper of crafting and buying, unknown when neither is.</summary>
    public long? AcquisitionCost => (CraftCost, ItemPrice) switch
    {
        ({ } craft, { } buy) => Math.Min(craft, buy),
        _ => CraftCost ?? ItemPrice,
    };

    /// <summary>Gets whether buying is the cheaper way.</summary>
    public bool IsDirectBuy => AcquisitionCost is { } cost && ItemPrice == cost;

    /// <summary>Gets the revenue less the cost.</summary>
    public long? Profit => AcquisitionCost is { } cost && Revenue is { } revenue ? revenue - cost : null;

    /// <summary>Gets the profit over the cost, in percent; none for a cost of 0.</summary>
    public double? Roi => Profit is { } profit && AcquisitionCost is { } cost and not 0 ? (double)profit / cost * 100 : null;

    /// <summary>Gets the coefficient at which breaking pays the cost back, in percent.</summary>
    public double? BreakEvenCoefficient => Coefficient is { } coefficient && AcquisitionCost is { } cost && Revenue is { } revenue and not 0 ? coefficient * cost / revenue : null;

    /// <summary>Gets whether the break-even coefficient is low enough to list the item.</summary>
    public bool IsWithinBreakEvenLimit => Brisage.WithinBreakEvenLimit(BreakEvenCoefficient);
}
