namespace D3B.App.ViewModels.Crafting;

/// <summary>The column the exos tab sorts its rows by (D630).</summary>
internal enum ExoSort
{
    /// <summary>The margin, in kamas: the default.</summary>
    Margin,

    /// <summary>The item's name.</summary>
    Name,

    /// <summary>The item's level.</summary>
    Level,

    /// <summary>The item's type.</summary>
    Type,

    /// <summary>The exo or overmage.</summary>
    Stat,

    /// <summary>The cheapest object with it.</summary>
    Listed,

    /// <summary>The cheapest base.</summary>
    Base,

    /// <summary>What making it costs.</summary>
    Cost,

    /// <summary>The margin over the cost.</summary>
    MarginRate,

    /// <summary>How many of the item sold over the month.</summary>
    SoldMonth,
}
