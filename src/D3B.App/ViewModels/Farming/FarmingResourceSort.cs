namespace D3B.App.ViewModels.Farming;

/// <summary>The column the farming page's resources are sorted by (D611, D613).</summary>
internal enum FarmingResourceSort
{
    /// <summary>What the fights' drops of it are worth.</summary>
    Value,

    /// <summary>How many the marketplace sells a day over the month.</summary>
    Volume,

    /// <summary>How many days the marketplace takes to sell what the fights bring.</summary>
    DaysToSell,
}
