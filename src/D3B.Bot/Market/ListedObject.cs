using System.Collections.Immutable;

namespace D3B.Bot.Market;

/// <summary>One object a marketplace lists of an equipment item: the offer, its price of one and its lines (D630).</summary>
/// <param name="Uid">The offer, which a purchase names.</param>
/// <param name="Price">Its price of one, in kamas.</param>
/// <param name="Effects">Its effects that are numbers, in the order the marketplace lists them.</param>
public sealed record ListedObject(int Uid, long Price, ImmutableArray<ListedEffect> Effects)
{
    /// <inheritdoc/>
    public bool Equals(ListedObject? other)
    {
        return other is not null && Uid == other.Uid && Price == other.Price && Effects.SequenceEqual(other.Effects);
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        return HashCode.Combine(Uid, Price, Effects.Length);
    }
}
