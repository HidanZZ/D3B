using System.Collections.Immutable;
using D3B.Bot.Market;

namespace D3B.Bot.Smithmagic;

/// <summary>A listed object read against its item's natural lines: how well its lines rolled and the exos and overmages it has (D630).</summary>
/// <param name="Offer">The object, as the marketplace listed it.</param>
/// <param name="Roll">How well its lines rolled, from 0 for each at its minimum to 1 for each at its maximum.</param>
/// <param name="Stats">Its exos and overmages.</param>
public sealed record ExoObject(ListedObject Offer, double Roll, ImmutableArray<ExoStat> Stats)
{
    /// <summary>Gets its price of one, in kamas.</summary>
    public long Price => Offer.Price;

    /// <summary>Gets whether it has an exo.</summary>
    public bool HasExo => Stats.Any(stat => stat.IsExo);

    /// <inheritdoc/>
    public bool Equals(ExoObject? other)
    {
        return other is not null && Offer.Equals(other.Offer) && Roll.Equals(other.Roll) && Stats.SequenceEqual(other.Stats);
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        return HashCode.Combine(Offer, Roll, Stats.Length);
    }
}
