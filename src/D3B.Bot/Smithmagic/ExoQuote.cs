namespace D3B.Bot.Smithmagic;

/// <summary>What making an exo or an overmage of an item costs against what the marketplace sells it for (D605).</summary>
/// <remarks>
/// <para>
/// The cost is a base, the cheapest object of no exo rolled as asked (<see cref="ExoListing.Base"/>), and as many exo runes as
/// it takes on average, one over the chance one takes: each the rune's price and what restores the weight it takes from the
/// item's lines, the rune's weight at the cheapest weight of the runes of the item's own lines. That is the worst case, each
/// exo rune that fails taking its whole weight from the lines; the marketplace's tax is not counted.
/// </para>
/// <para>The margin is the cheapest object with the stat less the cost.</para>
/// </remarks>
public sealed record ExoQuote
{
    /// <summary>Gets the exo or overmage.</summary>
    public required ExoStat Stat { get; init; }

    /// <summary>Gets the cheapest object with it, whatever its roll, or <see langword="null"/> when none is listed.</summary>
    public ExoObject? Listed { get; init; }

    /// <summary>Gets the cheapest base to add it to, or <see langword="null"/> when none is listed.</summary>
    public ExoObject? Base { get; init; }

    /// <summary>Gets the least roll asked of the base, from 0 to 1.</summary>
    public double MinimumRoll { get; init; }

    /// <summary>Gets the rune that adds it, the characteristic's normal one, or <see langword="null"/> when the client has none.</summary>
    public RuneDefinition? Rune { get; init; }

    /// <summary>Gets the rune's price of one, or <see langword="null"/> when unknown.</summary>
    public long? RunePrice { get; init; }

    /// <summary>Gets the rune whose weight is the cheapest of those of the item's own lines, or <see langword="null"/> when none has a price.</summary>
    public RuneDefinition? RestoreRune { get; init; }

    /// <summary>Gets what restoring the weight one exo rune takes from the lines costs, or <see langword="null"/> when unknown.</summary>
    public long? RestorePrice { get; init; }

    /// <summary>Gets the chance an exo rune takes, as a fraction.</summary>
    public required double Chance { get; init; }

    /// <summary>Gets what the runs recorded of it gave, which <see cref="Chance"/> was measured on, or <see langword="null"/> when it is the one assumed.</summary>
    public ExoRate? Rate { get; init; }

    /// <summary>Gets how many exo runes it takes on average.</summary>
    public double Attempts => 1 / Chance;

    /// <summary>Gets what the exo runes cost on average, or <see langword="null"/> when a price is unknown.</summary>
    public long? RunesCost => RunePrice is { } rune && RestorePrice is { } restore ? (long)Math.Ceiling(Attempts * (rune + restore)) : null;

    /// <summary>Gets what making it costs, the base and the runes, or <see langword="null"/> when a price is unknown.</summary>
    public long? Cost => Base is { } bought && RunesCost is { } runes ? bought.Price + runes : null;

    /// <summary>Gets the cheapest price with it less the cost, or <see langword="null"/> when either is unknown.</summary>
    public long? Margin => Listed is { } listed && Cost is { } cost ? listed.Price - cost : null;

    /// <summary>Gets the margin over the cost, or <see langword="null"/> when either is unknown.</summary>
    public double? MarginRate => Margin is { } margin && Cost is { } cost && cost > 0 ? margin / (double)cost : null;

    /// <summary>Gets whether every price it needs is known.</summary>
    public bool IsComplete => Margin is not null;

    /// <summary>Prices an exo or an overmage of an item.</summary>
    /// <param name="listing">The item's listing, read, or <see langword="null"/> when none was seen.</param>
    /// <param name="stat">The exo or overmage.</param>
    /// <param name="ranges">The item's natural lines.</param>
    /// <param name="catalog">The ordinary runes.</param>
    /// <param name="priceOf">Gives a rune's price of one, or <see langword="null"/> when unknown.</param>
    /// <param name="chance">The chance an exo rune takes before any run is recorded, as a fraction.</param>
    /// <param name="minimumRoll">The least roll asked of the base, from 0 to 1.</param>
    /// <param name="rate">What the runs recorded of the exo gave, or <see langword="null"/> of none; an overmage's are never recorded.</param>
    /// <returns>The quote.</returns>
    public static ExoQuote Of(ExoListing? listing, ExoStat stat, IReadOnlyList<NaturalRange> ranges, IReadOnlyList<RuneDefinition> catalog, Func<int, long?> priceOf, double chance, double minimumRoll, ExoRate? rate)
    {
        ArgumentNullException.ThrowIfNull(ranges);
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(priceOf);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(chance);

        var rune = catalog.FirstOrDefault(rune => rune.CharacteristicId == stat.Characteristic && rune.Tier is RuneTier.Normal);
        var measured = rate is { Attempts: > 0 } ? rate : null;
        var quote = new ExoQuote
        {
            Stat = stat,
            Listed = listing?.Cheapest(stat),
            Base = listing?.Base(stat, minimumRoll),
            MinimumRoll = minimumRoll,
            Rune = rune,
            RunePrice = rune is null ? null : priceOf(rune.TemplateId),
            Chance = measured is { } runs ? runs.ChanceOf(chance) : chance,
            Rate = measured,
        };

        if (rune is null)
            return quote;

        var lines = ranges.Where(range => ExoListing.TopOf(range) > 0).Select(range => range.CharacteristicId).ToHashSet();

        // An item of no line a rune raises has no weight to restore.
        if (lines.Count is 0)
            return quote with { RestorePrice = 0 };

        RuneDefinition? cheapest = null;
        long cheapestPrice = 0;

        foreach (var restore in catalog)
        {
            if (!lines.Contains(restore.CharacteristicId) || restore.WeightUnits <= 0 || priceOf(restore.TemplateId) is not { } price)
                continue;

            if (cheapest is null || price * (double)cheapest.WeightUnits < cheapestPrice * (double)restore.WeightUnits)
                (cheapest, cheapestPrice) = (restore, price);
        }

        return cheapest is null
            ? quote
            : quote with { RestoreRune = cheapest, RestorePrice = (long)Math.Ceiling(rune.WeightUnits * (double)cheapestPrice / cheapest.WeightUnits) };
    }
}
