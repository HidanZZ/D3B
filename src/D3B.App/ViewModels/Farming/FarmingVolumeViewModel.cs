namespace D3B.App.ViewModels.Farming;

/// <summary>How much of an item the marketplace sells, and how long it takes to sell what the fights bring, as the farming page shows them (D627).</summary>
internal sealed record FarmingVolumeViewModel
{
    /// <summary>Gets how many sell a day over the month, said, or a dash without a history.</summary>
    public required string SoldPerDay { get; init; }

    /// <summary>Gets how many days the marketplace takes to sell what the fights bring, said, or a dash without a history.</summary>
    public required string DaysToSell { get; init; }

    /// <summary>Gets the last 24 hours', the week's and the month's sales and prices, and the history's age, for the tooltip.</summary>
    public required string Tip { get; init; }

    /// <summary>Gets each day's sales over the month, the oldest first, a day without sales at 0, for the tooltip's line.</summary>
    public IReadOnlyList<double> Days { get; init; } = [];

    /// <summary>Gets how many sell a day over the month, or <see langword="null"/> without a history.</summary>
    public double? PerDay { get; init; }

    /// <summary>Gets how many days selling what the fights bring takes, or <see langword="null"/> without a history.</summary>
    public double? DaysValue { get; init; }

    /// <summary>Gets whether selling what the fights bring takes longer than the page allows.</summary>
    public bool IsOversupplied { get; init; }

    /// <summary>Gets whether no history of the item is known.</summary>
    public bool IsUnknown => PerDay is null;

    /// <summary>Gets whether the tooltip's line has days to draw.</summary>
    public bool HasDays => Days.Count > 1;
}
