namespace D3B.App.ViewModels.Crafting;

/// <summary>What the craft page's exos tab keeps, how it reckons and how it is sorted, as the app remembers it between two starts (D618).</summary>
internal sealed record ExoFilter
{
    /// <summary>Gets the item types kept; none keeps every type.</summary>
    public IReadOnlyList<int> Types { get; init; } = [];

    /// <summary>Gets the lowest level kept.</summary>
    public int MinLevel { get; init; } = 1;

    /// <summary>Gets the highest level kept.</summary>
    public int MaxLevel { get; init; } = 200;

    /// <summary>Gets the stats kept, each an exo's characteristic or <see cref="ExoRankingViewModel.Overmages"/>; none keeps every one.</summary>
    public IReadOnlyList<int> Stats { get; init; } = [];

    /// <summary>Gets the least roll of a base, in percent, an item's setup may set another.</summary>
    public int MinimumRoll { get; init; } = ExoDefaults.DefaultMinimumRoll;

    /// <summary>Gets the chance an exo rune takes, in percent, an item's setup may set another.</summary>
    public decimal Chance { get; init; } = ExoDefaults.DefaultChance;

    /// <summary>Gets the text the items' names contain.</summary>
    public string Search { get; init; } = "";

    /// <summary>Gets the column the rows are sorted by.</summary>
    public ExoSort Sort { get; init; }

    /// <summary>Gets whether they go from the least.</summary>
    public bool Ascending { get; init; }
}
