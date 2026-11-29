using System.Collections.Immutable;

namespace D3B.Bot.Smithmagic;

/// <summary>The ordinary runes the strategy chooses among, each family its normal, Pa and Ra runes (D590).</summary>
/// <remarks>Ported from the owner's earlier tool, <c>build_ordinary_rune_catalog</c> and its checks, so that the same runes give the same choices.</remarks>
public static class RuneCatalog
{
    /// <summary>The type of an ordinary rune.</summary>
    public const int RuneTypeId = 78;

    /// <summary>How many hundredths a unit of weight counts, the magic pool's unit.</summary>
    public const int WeightScale = 100;

    private static readonly RuneTier[] _tiers = [RuneTier.Normal, RuneTier.Pa, RuneTier.Ra];

    /// <summary>Builds the catalog from the game's runes: those of <see cref="RuneTypeId"/> raising a characteristic by a positive bonus and weight, each family's tiers by increasing bonus.</summary>
    /// <param name="runes">The runes.</param>
    /// <returns>The catalog, by characteristic, then bonus, then item.</returns>
    /// <exception cref="ArgumentException">A family has more than three runes, two of one bonus, or a weight that is no whole number of hundredths.</exception>
    public static ImmutableArray<RuneDefinition> BuildOrdinary(IEnumerable<RawRune> runes)
    {
        ArgumentNullException.ThrowIfNull(runes);

        var ordinary = runes.Where(rune => rune.TypeId == RuneTypeId && rune.CharacteristicId > 0 && rune.Value > 0 && rune.Weight > 0);
        var result = new List<RuneDefinition>();

        foreach (var family in ordinary.GroupBy(rune => rune.CharacteristicId).OrderBy(family => family.Key))
        {
            var members = family.OrderBy(rune => rune.Value).ThenBy(rune => rune.Id).ToList();

            if (members.Count > 3)
                throw new ArgumentException($"ordinary rune family for characteristic {family.Key} has {members.Count} members, expected at most 3", nameof(runes));

            if (members.Select(rune => rune.Value).Distinct().Count() != members.Count)
                throw new ArgumentException($"ordinary rune family for characteristic {family.Key} has duplicate bonus values", nameof(runes));

            for (var position = 0; position < members.Count; position++)
            {
                var rune = members[position];

                // As the earlier tool did through its decimal text: a weight is kept only when it is whole hundredths.
                var scaled = (decimal)rune.Weight * WeightScale;

                if (scaled != decimal.Truncate(scaled))
                    throw new ArgumentException($"Rune {rune.Id}: weight {rune.Weight} cannot be represented as integral centiweight units", nameof(runes));

                result.Add(new RuneDefinition(rune.Id, rune.CharacteristicId, _tiers[position], (int)rune.Value, (int)scaled, rune.EffectId));
            }
        }

        return [.. result.OrderBy(rune => rune.CharacteristicId).ThenBy(rune => rune.Bonus).ThenBy(rune => rune.TemplateId)];
    }

    /// <summary>Checks a catalog: each family at most three runes, each of its own bonus.</summary>
    /// <param name="catalog">The catalog.</param>
    /// <exception cref="ArgumentException">It does not hold.</exception>
    public static void Validate(IEnumerable<RuneDefinition> catalog)
    {
        ArgumentNullException.ThrowIfNull(catalog);

        foreach (var family in catalog.GroupBy(rune => rune.CharacteristicId))
        {
            var members = family.ToList();

            if (members.Count > 3)
                throw new ArgumentException($"Catalog has {members.Count} entries for characteristic {family.Key}, expected at most 3", nameof(catalog));

            if (members.Select(rune => rune.Bonus).Distinct().Count() != members.Count)
                throw new ArgumentException($"Catalog has duplicate bonuses for characteristic {family.Key}", nameof(catalog));
        }
    }
}
