using System.Collections.Immutable;

namespace D3B.Bot.Smithmagic;

/// <summary>Reads the workshop into a <see cref="StrategySnapshot"/>, or pauses, fail-closed, on what it does not understand (D603).</summary>
/// <remarks>Ported from the owner's earlier tool, <c>normalize_strategy_snapshot</c>.</remarks>
public static class StrategySnapshots
{
    // A pool more than a thousandth of a weight off whole hundredths is read as something else than the pool.
    private const double ReliquatEpsilon = 0.001;

    /// <summary>Reads the workshop.</summary>
    /// <param name="target">The item in the workshop and its magic pool.</param>
    /// <param name="liveRunes">The runes the workshop may use.</param>
    /// <param name="plans">The lines worked on.</param>
    /// <param name="catalog">The ordinary runes.</param>
    /// <param name="effectCharacteristics">The characteristic each effect the client knows changes, 0 for one that changes none.</param>
    /// <param name="allowOvermage">Whether a line above its natural maximum reads, as the DofusFM strategy allows.</param>
    /// <param name="readOnlyCharacteristics">Characteristics read and never worked on, such as a malus line's.</param>
    /// <param name="trackedCharacteristics">Characteristics read though no plan names them, such as an exo's.</param>
    /// <returns>The snapshot, or the pause.</returns>
    public static SnapshotReading Normalize(
        ForgeTarget target,
        IReadOnlyList<ForgeItem> liveRunes,
        IReadOnlyList<LinePlan> plans,
        IReadOnlyList<RuneDefinition> catalog,
        IReadOnlyDictionary<int, int> effectCharacteristics,
        bool allowOvermage = false,
        IReadOnlyCollection<int>? readOnlyCharacteristics = null,
        IReadOnlyCollection<int>? trackedCharacteristics = null)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(liveRunes);
        ArgumentNullException.ThrowIfNull(plans);
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(effectCharacteristics);

        var readOnly = readOnlyCharacteristics ?? [];
        var planned = new HashSet<int>();

        foreach (var plan in plans)
        {
            if (!planned.Add(plan.CharacteristicId))
                return Pause($"Duplicate line plan for characteristic {plan.CharacteristicId}");

            if (plan.NaturalMin < 0 || plan.NaturalMax < plan.NaturalMin)
                return Pause($"Negative or contradictory natural range [{plan.NaturalMin}, {plan.NaturalMax}] for characteristic {plan.CharacteristicId}");

            if (plan.Floor < 0 || plan.Floor > plan.NaturalMax)
                return Pause($"Floor {plan.Floor} outside allowed range [0, {plan.NaturalMax}] for characteristic {plan.CharacteristicId}");
        }

        RuneCatalog.Validate(catalog);

        var eligible = catalog.Select(rune => rune.CharacteristicId).ToHashSet();
        var mutableEffects = catalog.Where(rune => rune.EffectId is not null).GroupBy(rune => rune.CharacteristicId).ToDictionary(family => family.Key, family => family.Select(rune => rune.EffectId!.Value).ToHashSet());
        var values = new Dictionary<int, List<int>>();

        foreach (var effect in target.Item.Effects)
        {
            if (effect.Value is { } value)
            {
                if (!effectCharacteristics.TryGetValue(effect.EffectId, out var characteristic))
                    return Pause($"Unmapped direct numeric effect {effect.EffectId} with value {value}");

                if (readOnly.Contains(characteristic))
                    continue;

                // A line raised by its own runes reads only from their effect: another effect of the same characteristic, such
                // as a weapon's, is not the line.
                if (mutableEffects.TryGetValue(characteristic, out var own) && !own.Contains(effect.EffectId))
                    continue;

                if (value < 0)
                    return Pause($"Negative effect value {value} for characteristic {characteristic} (effect {effect.EffectId})");

                if (!values.TryGetValue(characteristic, out var list))
                    values[characteristic] = list = [];

                list.Add(value);
            }
            else if (effect.IsComplex && (!effectCharacteristics.TryGetValue(effect.EffectId, out var complex) || eligible.Contains(complex)))
            {
                return Pause($"Complex mutable effect {effect.EffectId} has nonempty raw value");
            }
        }

        foreach (var (characteristic, list) in values)
        {
            if (list.Count > 1)
                return Pause($"Duplicate protocol effects map to characteristic {characteristic}");
        }

        var tracked = trackedCharacteristics?.ToHashSet() ?? [];

        foreach (var characteristic in values.Keys)
        {
            if (eligible.Contains(characteristic) && !planned.Contains(characteristic) && !tracked.Contains(characteristic))
                return Pause($"Ordinary exo characteristic {characteristic} present in protocol but not in plans");
        }

        var current = new List<LineValue>();

        foreach (var plan in plans)
        {
            if (values.TryGetValue(plan.CharacteristicId, out var list))
            {
                if (list[0] > plan.NaturalMax && !allowOvermage)
                    return Pause($"Current value {list[0]} above natural max {plan.NaturalMax} for characteristic {plan.CharacteristicId}");

                current.Add(new LineValue(plan.CharacteristicId, list[0]));
            }
            else
            {
                current.Add(new LineValue(plan.CharacteristicId, 0));
            }
        }

        foreach (var characteristic in tracked.Where(characteristic => !planned.Contains(characteristic)))
            current.Add(new LineValue(characteristic, values.TryGetValue(characteristic, out var list) ? list[0] : 0));

        var scaled = target.Reliquat * RuneCatalog.WeightScale;

        if (!double.IsFinite(scaled))
            return Pause("Reliquat cannot be represented safely in centiweight units.");

        if (scaled < 0)
            return Pause("Negative reliquat in centiweight units.");

        var rounded = Math.Round(scaled, MidpointRounding.ToEven);

        if (Math.Abs(scaled - rounded) > ReliquatEpsilon * RuneCatalog.WeightScale)
            return Pause("Reliquat cannot be represented safely in centiweight units.");

        return new SnapshotReading(
            new StrategySnapshot
            {
                TargetTemplateId = target.Item.TemplateId,
                TargetInstanceId = target.Item.InstanceId,
                ReliquatUnits = (int)rounded,
                CurrentValues = [.. current.OrderBy(line => line.CharacteristicId)],
                LiveRunes = [.. liveRunes.OrderBy(rune => rune.TemplateId).ThenBy(rune => rune.InstanceId).Select(rune => new LiveRune(rune.TemplateId, rune.InstanceId, rune.Quantity))],
            },
            null);
    }

    private static SnapshotReading Pause(string reason)
    {
        return new SnapshotReading(null, new StrategyPause(reason));
    }
}
