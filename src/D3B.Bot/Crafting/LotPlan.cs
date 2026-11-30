using System.Collections.Immutable;

namespace D3B.Bot.Crafting;

/// <summary>The whole lots that buy exactly a quantity of an item, as the marketplace sells them (D598).</summary>
/// <param name="Quantity">The quantity wanted.</param>
/// <param name="Lots">The lots bought, the largest first.</param>
public sealed record LotPlan(int Quantity, ImmutableArray<LotPurchase> Lots)
{
    /// <summary>Gets how many of the quantity no lot on sale covers: a remainder under the smallest lot sold.</summary>
    public int Uncovered { get; init; }

    /// <summary>Gets whether the lots buy the whole quantity.</summary>
    public bool IsComplete => Uncovered == 0;

    /// <summary>Gets what the lots cost together, in kamas.</summary>
    public long Cost => Lots.Sum(lot => lot.Cost);

    /// <inheritdoc/>
    public bool Equals(LotPlan? other)
    {
        return other is not null && Quantity == other.Quantity && Uncovered == other.Uncovered && Lots.SequenceEqual(other.Lots);
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        return HashCode.Combine(Quantity, Uncovered, Lots.Length);
    }
}
