using D3B.Engine.Brisage;

namespace D3B.App.ViewModels.Crafting;

/// <summary>What the craft page's brisage keeps, how it reckons and how it is sorted, as the app remembers it between two starts (D686).</summary>
internal sealed record BrisageFilter
{
    /// <summary>Gets the item types kept; none keeps every type.</summary>
    public IReadOnlyList<int> Types { get; init; } = [];

    /// <summary>Gets the lowest level kept.</summary>
    public int MinLevel { get; init; } = 1;

    /// <summary>Gets the highest level kept.</summary>
    public int MaxLevel { get; init; } = 200;

    /// <summary>Gets the text the items' names contain.</summary>
    public string Search { get; init; } = "";

    /// <summary>Gets the least profit kept, or <see langword="null"/> for any.</summary>
    public long? MinProfit { get; init; }

    /// <summary>Gets the least return kept, in percent, or <see langword="null"/> for any.</summary>
    public double? MinRoi { get; init; }

    /// <summary>Gets the highest break-even coefficient kept, in percent.</summary>
    public double MaxBreakEven { get; init; } = Brisage.MaxBreakEvenCoefficient;

    /// <summary>Gets whether only the items that earn are kept.</summary>
    public bool OnlyProfitable { get; init; }

    /// <summary>Gets the column the rows are sorted by.</summary>
    public BrisageSort Sort { get; init; }

    /// <summary>Gets whether they go from the least.</summary>
    public bool Ascending { get; init; }

    /// <summary>Gets the game server whose coefficients are read, or <see langword="null"/> for the last one imported.</summary>
    public string? Server { get; init; }

    /// <summary>Gets which roll the lines are read with.</summary>
    public BrisageJet Jet { get; init; }

    /// <summary>Gets how the runes are counted.</summary>
    public RuneRounding Rounding { get; init; }

    /// <summary>Gets the prices the player gave runes, by rune, over the marketplace's.</summary>
    public IReadOnlyDictionary<int, long> RunePrices { get; init; } = new Dictionary<int, long>();
}
