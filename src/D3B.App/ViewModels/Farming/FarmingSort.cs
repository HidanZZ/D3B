namespace D3B.App.ViewModels.Farming;

/// <summary>The column the farming page's ranking is sorted by (D623).</summary>
internal enum FarmingSort
{
    /// <summary>What the drops are worth over the fights.</summary>
    Value,

    /// <summary>What they are worth an hour.</summary>
    PerHour,

    /// <summary>The monster's name.</summary>
    Name,

    /// <summary>The monster's level.</summary>
    Level,
}
