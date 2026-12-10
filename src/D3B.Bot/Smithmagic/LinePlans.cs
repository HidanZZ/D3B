using System.Collections.Immutable;
namespace D3B.Bot.Smithmagic;

/// <summary>The lines smithmagic works on, from an item's natural ranges and what the player asks of each (D615).</summary>
/// <remarks>Ported from the owner's earlier tool, <c>build_line_plans</c>.</remarks>
public static class LinePlans
{
    /// <summary>Builds the plans: each line of the item that an ordinary rune raises and that is no malus, in the item's order.</summary>
    /// <param name="ranges">The item's lines, in its order.</param>
    /// <param name="targets">What the player asks of each such line, one each.</param>
    /// <param name="catalog">The ordinary runes.</param>
    /// <returns>The plans.</returns>
    /// <exception cref="ArgumentException">A target is repeated or names no such line, such a line has none, a range contradicts itself, or a floor is outside 0 and the most the game lets the line reach (D651).</exception>
    public static ImmutableArray<LinePlan> Build(IReadOnlyList<NaturalRange> ranges, IReadOnlyList<RuneLine> targets, IReadOnlyList<RuneDefinition> catalog)
    {
        ArgumentNullException.ThrowIfNull(ranges);
        ArgumentNullException.ThrowIfNull(targets);
        ArgumentNullException.ThrowIfNull(catalog);

        var runeCharacteristics = catalog.Select(rune => rune.CharacteristicId).ToHashSet();
        var eligible = ranges.Where(range => runeCharacteristics.Contains(range.CharacteristicId) && range.Minimum >= 0).Select(range => range.CharacteristicId).ToHashSet();
        var byCharacteristic = new Dictionary<int, RuneLine>();

        foreach (var target in targets)
        {
            if (byCharacteristic.ContainsKey(target.Characteristic))
                throw new ArgumentException($"Duplicate target for characteristic {target.Characteristic}", nameof(targets));

            if (!eligible.Contains(target.Characteristic))
                throw new ArgumentException($"Target characteristic {target.Characteristic} not found in eligible rune set", nameof(targets));

            byCharacteristic[target.Characteristic] = target;
        }

        var plans = new List<LinePlan>();

        foreach (var range in ranges)
        {
            if (!eligible.Contains(range.CharacteristicId))
                continue;

            if (!byCharacteristic.TryGetValue(range.CharacteristicId, out var target))
                throw new ArgumentException($"Eligible characteristic {range.CharacteristicId} has no LineTarget", nameof(targets));

            var maximum = range.Maximum == 0 ? range.Minimum : range.Maximum;

            if (range.Minimum < 0 || maximum < range.Minimum)
                throw new ArgumentException($"Negative or contradictory natural range [{range.Minimum}, {maximum}] for characteristic {range.CharacteristicId}", nameof(ranges));

            var most = Overmage.MostOf([], range.CharacteristicId, ranges, catalog);

            if (target.Floor < 0 || target.Floor > most)
                throw new ArgumentException($"Floor {target.Floor} outside allowed range [0, {most}] for characteristic {range.CharacteristicId}", nameof(targets));

            // A target past the maximum is DofusFM's goal up to the maximum, then the overmage the run tries for (D651).
            plans.Add(new LinePlan(range.CharacteristicId, plans.Count, range.Minimum, maximum, Math.Min(target.Floor, maximum), target.Ignored, !target.Ignored && target.Floor > maximum ? target.Floor : null));
        }

        return [.. plans];
    }
}
