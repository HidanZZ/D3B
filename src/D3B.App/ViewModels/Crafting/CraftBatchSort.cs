namespace D3B.App.ViewModels.Crafting;

/// <summary>The column the craft page's batch is sorted by (D602).</summary>
internal enum CraftBatchSort
{
    /// <summary>What one craft earns over its cost.</summary>
    Profit,

    /// <summary>The item's name.</summary>
    Name,

    /// <summary>The item's level.</summary>
    Level,

    /// <summary>The item's type.</summary>
    Type,

    /// <summary>What one craft costs.</summary>
    Cost,

    /// <summary>The item's price on the marketplace.</summary>
    Sell,

    /// <summary>The profit over the cost.</summary>
    Margin,

    /// <summary>How many the marketplace sold over the last 24 hours.</summary>
    SoldDay,

    /// <summary>How many it sold over the last 7 days.</summary>
    SoldWeek,

    /// <summary>How many it sold over the last 30 days.</summary>
    SoldMonth,

    /// <summary>The profit times how many sell a day over the month.</summary>
    ProfitPerDay,
}
