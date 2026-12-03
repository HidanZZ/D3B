using System.Collections.Immutable;

namespace D3B.Bot.Smithmagic;

/// <summary>Whether and how a smithmagic run buys the runes it lacks on the runes' marketplace, saved with the item's setup (D607, D609).</summary>
/// <remarks>
/// Off unless the player turns it on. A run restocks once a rune it needs is out, none left: one trip then buys one lot of
/// each rune of the setup out at that moment, the lot each rune's own (<see cref="LotOf"/>), never paying one more than its
/// cap (<see cref="MaxUnitPrice"/>), nor spending more than <see cref="SpendLimit"/> on its purchases.
/// </remarks>
public sealed record RestockSetup
{
    /// <summary>The lot a rune is bought by when its setup names none.</summary>
    public const int DefaultLot = 10;

    /// <summary>Gets the lots a rune may be bought by: the runes' marketplace sells by 1, 10, 100 and 1,000, and a restock by the first three.</summary>
    public static ImmutableArray<int> LotSizes { get; } = [1, 10, 100];

    /// <summary>Gets whether the run restocks rather than stops when a rune it chose is not at hand.</summary>
    public bool Enabled { get; init; }

    /// <summary>Gets the lot each rune is bought by, by rune, one of <see cref="LotSizes"/>; a rune it does not name is bought by <see cref="DefaultLot"/>.</summary>
    public ImmutableSortedDictionary<int, int> Lots { get; init; } = ImmutableSortedDictionary<int, int>.Empty;

    /// <summary>Gets how the price of one rune is capped.</summary>
    public RestockPrice Price { get; init; }

    /// <summary>Gets the margin over a rune's price that <see cref="RestockPrice.Auto"/> allows, in percent.</summary>
    public int Margin { get; init; } = 20;

    /// <summary>Gets the most one of each rune may cost, by rune, which <see cref="RestockPrice.Fixed"/> reads.</summary>
    public ImmutableSortedDictionary<int, long> Caps { get; init; } = ImmutableSortedDictionary<int, long>.Empty;

    /// <summary>Gets the most kamas a run's purchases may cost.</summary>
    public long SpendLimit { get; init; } = 100_000;

    /// <summary>Gets the lot a rune is bought by.</summary>
    /// <param name="rune">The rune.</param>
    /// <returns>Its lot, <see cref="DefaultLot"/> when none of <see cref="LotSizes"/> is set.</returns>
    public int LotOf(int rune)
    {
        return Lots.TryGetValue(rune, out var lot) && LotSizes.Contains(lot) ? lot : DefaultLot;
    }

    /// <summary>Gets the most one of a rune may cost.</summary>
    /// <param name="rune">The rune.</param>
    /// <param name="price">Its price of one for <see cref="RestockPrice.Auto"/>: the one known before the trip, else the one the trip just listed.</param>
    /// <returns>The cap, or <see langword="null"/> when the rune is not to be bought: no price for <see cref="RestockPrice.Auto"/>, no cap set for <see cref="RestockPrice.Fixed"/>.</returns>
    public long? MaxUnitPrice(int rune, long? price)
    {
        if (Price is RestockPrice.Fixed)
            return Caps.TryGetValue(rune, out var cap) && cap > 0 ? cap : null;

        return price is { } known && known > 0 ? known * (100 + Math.Max(0, Margin)) / 100 : null;
    }

    /// <inheritdoc/>
    public bool Equals(RestockSetup? other)
    {
        return other is not null && Enabled == other.Enabled && Price == other.Price && Margin == other.Margin
            && SpendLimit == other.SpendLimit && Caps.SequenceEqual(other.Caps) && Lots.SequenceEqual(other.Lots);
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        return HashCode.Combine(Enabled, Price, Margin, SpendLimit, Caps.Count, Lots.Count);
    }
}
