namespace D3B.App.ViewModels.Crafting;

/// <summary>The column the craft page's brisage is sorted by (D686).</summary>
internal enum BrisageSort
{
    /// <summary>What breaking earns over what the item cost.</summary>
    Profit,

    /// <summary>The item's name.</summary>
    Name,

    /// <summary>The item's level.</summary>
    Level,

    /// <summary>The item's type.</summary>
    Type,

    /// <summary>The item's coefficient.</summary>
    Coefficient,

    /// <summary>What breaking it brings at its best.</summary>
    Revenue,

    /// <summary>What getting it costs, crafted or bought.</summary>
    Cost,

    /// <summary>The profit over the cost.</summary>
    Roi,

    /// <summary>The coefficient at which breaking pays the cost back.</summary>
    BreakEven,
}
