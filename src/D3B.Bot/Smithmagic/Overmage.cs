namespace D3B.Bot.Smithmagic;

/// <summary>How far past its natural maximum the game lets a line go, an overmage, as a setup's target may ask (D651).</summary>
/// <remarks>
/// A line's weight is its value at its normal rune's weight by point. The game lets a rune take a line past its maximum while
/// the line's whole weight after it, with the part past their maximum of the other lines already past theirs, stays within
/// <see cref="MostWeight"/>: 10 critical hits at most, of 10 of weight each, and none past a maximum that already weighs more.
/// </remarks>
public static class Overmage
{
    /// <summary>The most weight a line past its maximum may reach, the other lines' overmages counted.</summary>
    public const int MostWeight = 101;

    // The same, in the catalog's hundredths of weight.
    private const int MostUnits = MostWeight * RuneCatalog.WeightScale;

    /// <summary>Gets the most a line's target may be, the other lines' targets as they are: its natural maximum, or above it as far as the game lets it go.</summary>
    /// <param name="lines">The setup's lines; the line's own is left out.</param>
    /// <param name="characteristic">The line.</param>
    /// <param name="ranges">The item's natural lines.</param>
    /// <param name="catalog">The ordinary runes, whose normal one weighs the line.</param>
    /// <returns>The most its target may be.</returns>
    /// <exception cref="ArgumentException">The item has no such line.</exception>
    public static int MostOf(IReadOnlyList<RuneLine> lines, int characteristic, IReadOnlyList<NaturalRange> ranges, IReadOnlyList<RuneDefinition> catalog)
    {
        ArgumentNullException.ThrowIfNull(lines);
        ArgumentNullException.ThrowIfNull(ranges);
        ArgumentNullException.ThrowIfNull(catalog);

        var range = RangeOf(characteristic, ranges) ?? throw new ArgumentException($"Item has no line of characteristic {characteristic}", nameof(characteristic));
        var maximum = MaximumOf(range);

        if (NormalOf(characteristic, catalog) is not { } rune)
            return maximum;

        // The most the line weighs alone, then lower while the other lines' overmages leave it no room.
        var others = lines.Where(line => line.Characteristic != characteristic).ToList();

        for (var most = (int)((long)MostUnits * rune.Bonus / rune.WeightUnits); most > maximum; most--)
        {
            if (Fits([.. others, new RuneLine { Characteristic = characteristic, Floor = most }], ranges, catalog))
                return most;
        }

        return maximum;
    }

    /// <summary>Gets whether the game would let every line reach its target: each line past its maximum, with the other lines' parts past theirs, within <see cref="MostWeight"/>.</summary>
    /// <param name="lines">The setup's lines.</param>
    /// <param name="ranges">The item's natural lines.</param>
    /// <param name="catalog">The ordinary runes.</param>
    /// <returns>Whether it would.</returns>
    public static bool Fits(IReadOnlyList<RuneLine> lines, IReadOnlyList<NaturalRange> ranges, IReadOnlyList<RuneDefinition> catalog)
    {
        ArgumentNullException.ThrowIfNull(lines);
        ArgumentNullException.ThrowIfNull(ranges);
        ArgumentNullException.ThrowIfNull(catalog);

        var overs = new List<(decimal Whole, decimal Past)>();

        foreach (var line in lines)
        {
            if (line.Ignored || RangeOf(line.Characteristic, ranges) is not { } range || NormalOf(line.Characteristic, catalog) is not { } rune)
                continue;

            var maximum = MaximumOf(range);

            if (line.Floor > maximum)
                overs.Add(Weigh(line.Floor, maximum, rune));
        }

        var past = overs.Sum(over => over.Past);

        return overs.All(over => over.Whole + past - over.Past <= MostUnits);
    }

    /// <summary>Gets whether the game would let a rune take a line to a value: within its maximum, or past it with the other lines' parts past theirs within <see cref="MostWeight"/>.</summary>
    /// <param name="snapshot">The workshop now.</param>
    /// <param name="plan">The line.</param>
    /// <param name="projected">Its value should the rune land.</param>
    /// <param name="plans">The lines, of which those past their maximum now count.</param>
    /// <param name="catalog">The ordinary runes.</param>
    /// <returns>Whether it would.</returns>
    public static bool Allows(StrategySnapshot snapshot, LinePlan plan, int projected, IReadOnlyList<LinePlan> plans, IReadOnlyList<RuneDefinition> catalog)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(plans);
        ArgumentNullException.ThrowIfNull(catalog);

        var characteristic = plan.CharacteristicId;

        if (projected <= plan.NaturalMax)
            return true;

        if (NormalOf(characteristic, catalog) is not { } rune)
            return false;

        var others = plans
            .Where(other => other.CharacteristicId != characteristic && snapshot.ValueOf(other.CharacteristicId) > other.NaturalMax)
            .Sum(other => NormalOf(other.CharacteristicId, catalog) is { } its ? Weigh(snapshot.ValueOf(other.CharacteristicId), other.NaturalMax, its).Past : 0);

        return Weigh(projected, plan.NaturalMax, rune).Whole + others <= MostUnits;
    }

    private static NaturalRange? RangeOf(int characteristic, IReadOnlyList<NaturalRange> ranges)
    {
        foreach (var range in ranges)
        {
            if (range.CharacteristicId == characteristic)
                return range;
        }

        return null;
    }

    private static int MaximumOf(NaturalRange range)
    {
        return range.Maximum == 0 ? range.Minimum : range.Maximum;
    }

    private static RuneDefinition? NormalOf(int characteristic, IReadOnlyList<RuneDefinition> catalog)
    {
        return catalog.FirstOrDefault(rune => rune.CharacteristicId == characteristic && rune.Tier is RuneTier.Normal);
    }

    // A line's whole weight at a value, and the part past its maximum, in hundredths, at its normal rune's weight by point.
    private static (decimal Whole, decimal Past) Weigh(int value, int maximum, RuneDefinition rune)
    {
        var perPoint = (decimal)rune.WeightUnits / rune.Bonus;

        return (value * perPoint, Math.Max(0, value - maximum) * perPoint);
    }
}
