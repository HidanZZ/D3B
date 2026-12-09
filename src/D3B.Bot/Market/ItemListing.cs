using System.Collections.Immutable;

namespace D3B.Bot.Market;

/// <summary>An equipment item's objects on a server's marketplace, as its listing last gave them, each with its lines (D630).</summary>
/// <remarks>
/// Kept whole rather than read: what an object is worth to a smith depends on the roll the player asks of a base, which
/// changes after the listing was read.
/// </remarks>
/// <param name="ItemId">The item.</param>
/// <param name="SeenAt">When the marketplace listed them.</param>
/// <param name="Objects">The objects, one an offer.</param>
public sealed record ItemListing(int ItemId, DateTimeOffset SeenAt, ImmutableArray<ListedObject> Objects)
{
    /// <inheritdoc/>
    public bool Equals(ItemListing? other)
    {
        return other is not null && ItemId == other.ItemId && SeenAt == other.SeenAt && Objects.SequenceEqual(other.Objects);
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        return HashCode.Combine(ItemId, SeenAt, Objects.Length);
    }
}
