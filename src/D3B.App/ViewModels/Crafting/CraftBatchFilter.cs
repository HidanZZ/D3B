namespace D3B.App.ViewModels.Crafting;

/// <summary>What the craft page's batch keeps and how it is sorted, as the app remembers it between two starts (D602).</summary>
internal sealed record CraftBatchFilter
{
    /// <summary>Gets the item types kept; none keeps every type.</summary>
    public IReadOnlyList<int> Types { get; init; } = [];

    /// <summary>Gets the lowest level kept.</summary>
    public int MinLevel { get; init; } = 1;

    /// <summary>Gets the highest level kept.</summary>
    public int MaxLevel { get; init; } = 200;

    /// <summary>Gets the profession whose crafts are kept, or <see langword="null"/> for every one.</summary>
    public int? Job { get; init; }

    /// <summary>Gets the text the items' names contain.</summary>
    public string Search { get; init; } = "";

    /// <summary>Gets whether only the items whose own price is known are kept.</summary>
    public bool OnlyPriced { get; init; }

    /// <summary>Gets the column the rows are sorted by.</summary>
    public CraftBatchSort Sort { get; init; }

    /// <summary>Gets whether they go from the least.</summary>
    public bool Ascending { get; init; }
}
