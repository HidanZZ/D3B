using System.Collections.Immutable;

namespace D3B.Bot.Smithmagic;

/// <summary>Whether and how a smithmagic run buys the runes it lacks on the runes' marketplace, saved with the item's setup (D594).</summary>
/// <remarks>
/// Off unless the player turns it on. A run restocks each rune of its own below <see cref="ReorderPoint"/> up to
/// <see cref="Quantity"/>, never paying one more than its cap (<see cref="MaxUnitPrice"/>), nor spending more than
/// <see cref="SpendLimit"/> on its purchases.
/// </remarks>
public sealed record RestockSetup
{
    /// <summary>Gets whether the run restocks rather than stops when a rune it chose is not at hand.</summary>
    public bool Enabled { get; init; }

    /// <summary>Gets how many of each rune a restock brings the bags to.</summary>
    public int Quantity { get; init; } = 100;

    /// <summary>Gets how the price of one rune is capped.</summary>
    public RestockPrice Price { get; init; }

    /// <summary>Gets the margin over a rune's known price that <see cref="RestockPrice.Auto"/> allows, in percent.</summary>
    public int Margin { get; init; } = 20;

    /// <summary>Gets the most one of each rune may cost, by rune, which <see cref="RestockPrice.Fixed"/> reads.</summary>
    public ImmutableSortedDictionary<int, long> Caps { get; init; } = ImmutableSortedDictionary<int, long>.Empty;

    /// <summary>Gets the most kamas a run's purchases may cost.</summary>
    public long SpendLimit { get; init; } = 100_000;

    /// <summary>Gets how few of a rune the bags hold for a trip to restock it too: a fifth of <see cref="Quantity"/>, at least one.</summary>
    public int ReorderPoint => Math.Max(1, Quantity / 5);

    /// <summary>Gets the most one of a rune may cost.</summary>
    /// <param name="rune">The rune.</param>
    /// <param name="known">Its price of one known before the trip, if any.</param>
    /// <returns>The cap, or <see langword="null"/> when the rune is not to be bought: no known price for <see cref="RestockPrice.Auto"/>, no cap set for <see cref="RestockPrice.Fixed"/>.</returns>
    public long? MaxUnitPrice(int rune, long? known)
    {
        if (Price is RestockPrice.Fixed)
            return Caps.TryGetValue(rune, out var cap) && cap > 0 ? cap : null;

        return known is { } price && price > 0 ? price * (100 + Math.Max(0, Margin)) / 100 : null;
    }

    /// <inheritdoc/>
    public bool Equals(RestockSetup? other)
    {
        return other is not null && Enabled == other.Enabled && Quantity == other.Quantity && Price == other.Price && Margin == other.Margin
            && SpendLimit == other.SpendLimit && Caps.SequenceEqual(other.Caps);
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        return HashCode.Combine(Enabled, Quantity, Price, Margin, SpendLimit, Caps.Count);
    }
}
