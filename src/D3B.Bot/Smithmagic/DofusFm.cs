using System.Collections.Frozen;

namespace D3B.Bot.Smithmagic;

/// <summary>The DofusFM strategy: a greedy choice of the next rune, and its exo (D615).</summary>
/// <remarks>
/// Ported from the owner's earlier tool, <c>choose_dofusfm_action</c> and <c>choose_dofusfm_exo_action</c>, which rebuilt
/// DofusFM's choice from its code: an overmage is paid for first, then the goals are raised in the order of their completion,
/// then the magic pool left is spent restoring the lines' maxima. Its tests are ported with it, the same inputs giving the
/// same rune.
/// </remarks>
public static class DofusFm
{
    // The most a rune's projected weight may reach past a line's maximum: 101 of weight.
    private const int OverweightUnits = Overmage.MostWeight * RuneCatalog.WeightScale;

    // The Wisdom's effect, which DofusFM uses to pay for an overmage of the same effect as another line's.
    private const int WisdomEffect = 124;

    // Prospecting's effect, whose remaining pool DofusFM never spends.
    private const int ProspectingEffect = 176;

    // What a rune's availability says when no stack holds it.
    private const string Unavailable = "unavailable";

    private static readonly int[] _damageEffects = [414, 418, 422, 424, 426, 428, 430];
    private static readonly FrozenSet<int> _damage = _damageEffects.ToFrozenSet();
    private static readonly FrozenSet<int> _characteristicPower = FrozenSet.Create(118, 119, 123, 124, 126, 138, 226);
    private static readonly FrozenSet<int> _dodgeRemovalLock = FrozenSet.Create(160, 161, 410, 412, 752, 753);
    private static readonly FrozenSet<int> _miscellaneous = FrozenSet.Create(111, 112, 115, 117, 128, 158, 178, 182, 220, 225);
    private static readonly FrozenSet<int> _simpleResistance = FrozenSet.Create(240, 241, 242, 243, 244, 416, 420);
    private static readonly FrozenSet<int> _percentResistance = FrozenSet.Create(210, 211, 212, 213, 214);
    private static readonly FrozenSet<int> _percentBonus = FrozenSet.Create(2800, 2803, 2804, 2807, 2808, 2812);
    private static readonly RuneTier[] _largestFirst = [RuneTier.Ra, RuneTier.Pa, RuneTier.Normal];
    private static readonly RuneTier[] _smallestFirst = [RuneTier.Normal, RuneTier.Pa, RuneTier.Ra];

    /// <summary>Chooses the next rune.</summary>
    /// <param name="snapshot">The workshop now.</param>
    /// <param name="linePlans">The lines worked on.</param>
    /// <param name="catalog">The ordinary runes.</param>
    /// <param name="keepPool">Whether the pool left is kept rather than spent toward the lines' maxima: an overmage's failure takes from it before any line (D651).</param>
    /// <returns>The rune, done once nothing is left to do, or a pause when the rune it wants is not at hand.</returns>
    public static StrategyDecision Choose(StrategySnapshot snapshot, IReadOnlyList<LinePlan> linePlans, IReadOnlyList<RuneDefinition> catalog, bool keepPool = false)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentNullException.ThrowIfNull(linePlans);
        ArgumentNullException.ThrowIfNull(catalog);

        RuneCatalog.Validate(catalog);

        var families = FamiliesOf(catalog);
        var effectIds = families.ToDictionary(family => family.Key, family => family.Value.Values.FirstOrDefault(rune => rune.EffectId is not null)?.EffectId);
        var plans = linePlans.OrderBy(plan => plan.Order).ToList();
        var goalPlans = plans.Where(plan => !plan.Ignored && plan.Floor > 0).ToList();
        var plansByEffect = new Dictionary<int, LinePlan>();

        foreach (var plan in plans)
        {
            if (effectIds.GetValueOrDefault(plan.CharacteristicId) is { } effect)
                plansByEffect[effect] = plan;
        }

        var skipped = new HashSet<int>();

        int Current(LinePlan plan)
        {
            return snapshot.ValueOf(plan.CharacteristicId);
        }

        RuneDefinition? Rune(int characteristicId, RuneTier tier)
        {
            return families.TryGetValue(characteristicId, out var family) && family.TryGetValue(tier, out var rune) ? rune : null;
        }

        List<LinePlan> Prioritize(bool byMaximum)
        {
            // By the completion of each goal, its value over its floor, or over its maximum, as exact fractions.
            return [.. goalPlans.OrderBy(plan => plan, Comparer<LinePlan>.Create((left, right) =>
                ((long)Current(left) * (byMaximum ? right.NaturalMax : right.Floor)).CompareTo((long)Current(right) * (byMaximum ? left.NaturalMax : left.Floor))))];
        }

        bool Fits(LinePlan plan, RuneDefinition rune)
        {
            return FitsAt(Current(plan), plan, rune);
        }

        StrategyDecision? Goal(LinePlan plan, StrategyPhase phase, string reason)
        {
            var tier = GoalTier(plan, Current(plan), effectIds.GetValueOrDefault(plan.CharacteristicId));
            var rune = Rune(plan.CharacteristicId, tier);

            if (rune is not null && !Fits(plan, rune))
            {
                skipped.Add(plan.CharacteristicId);

                return null;
            }

            return Action(snapshot, plan, rune, phase, reason);
        }

        // An overmaged line first, paid for by the normal rune of a goal.
        foreach (var overPlan in plans)
        {
            var overValue = Current(overPlan);

            if (Rune(overPlan.CharacteristicId, RuneTier.Normal) is not { } overNormal || overValue <= overPlan.NaturalMax)
                continue;

            var penalty = (overValue - overPlan.NaturalMax) * overNormal.WeightUnits;
            LinePlan? bestPlan = null;
            RuneDefinition? bestRune = null;
            var minimumWeight = OverweightUnits;

            foreach (var candidate in Prioritize(false).Where(plan => Rune(plan.CharacteristicId, RuneTier.Normal) is not null))
            {
                var normal = Rune(candidate.CharacteristicId, RuneTier.Normal)!;
                var overEffect = effectIds.GetValueOrDefault(overPlan.CharacteristicId);

                if (overEffect is not null && effectIds.GetValueOrDefault(candidate.CharacteristicId) == overEffect && plansByEffect.TryGetValue(WisdomEffect, out var wisdomPlan))
                {
                    var wisdomRune = Rune(wisdomPlan.CharacteristicId, RuneTier.Normal);

                    if (wisdomRune is not null && !Fits(wisdomPlan, wisdomRune))
                    {
                        skipped.Add(wisdomPlan.CharacteristicId);

                        continue;
                    }

                    return Action(snapshot, wisdomPlan, wisdomRune, StrategyPhase.Recovery, "special same-effect overmage branch");
                }

                if (!Fits(candidate, normal))
                {
                    skipped.Add(candidate.CharacteristicId);

                    continue;
                }

                if (normal.WeightUnits < minimumWeight)
                {
                    minimumWeight = normal.WeightUnits;
                    bestPlan = candidate;
                    bestRune = normal;
                }

                if (normal.WeightUnits <= penalty)
                    return Action(snapshot, candidate, normal, StrategyPhase.Recovery, $"overmage penalty {penalty}; first fitting normal rune");
            }

            if (bestPlan is not null)
                return Action(snapshot, bestPlan, bestRune, StrategyPhase.Recovery, $"overmage penalty {penalty}; lowest normal-rune weight fallback");

            break;
        }

        // Then the goals, in the order recovered from DofusFM.
        if (Prioritize(false) is [var first, ..] && Current(first) * 2 < first.Floor && Goal(first, StrategyPhase.Progressive, "first prioritized goal is below 50%") is { } half)
            return half;

        foreach (var plan in goalPlans)
        {
            if (!skipped.Contains(plan.CharacteristicId) && Current(plan) < MaxForOver(plan, effectIds.GetValueOrDefault(plan.CharacteristicId))
                && Goal(plan, StrategyPhase.Progressive, "first configured goal below overmage threshold") is { } threshold)
            {
                return threshold;
            }
        }

        foreach (var plan in goalPlans)
        {
            if (!skipped.Contains(plan.CharacteristicId) && Current(plan) < plan.Floor && Goal(plan, StrategyPhase.Progressive, "first configured goal below target") is { } below)
                return below;
        }

        // Then the pool left, spent restoring the lines' maxima.
        if (keepPool)
            return new StrategyDone("DofusFM reconstruction reached its goals; the reliquat is kept for an overmage.");

        if (snapshot.ReliquatUnits == 0)
            return new StrategyDone("DofusFM reconstruction exhausted its goals and reliquat.");

        foreach (var effect in _damageEffects)
        {
            foreach (var plan in goalPlans)
            {
                if (skipped.Contains(plan.CharacteristicId))
                    continue;

                if (Rune(plan.CharacteristicId, RuneTier.Normal) is { } normal && normal.EffectId == effect && Current(plan) < plan.NaturalMax && snapshot.ReliquatUnits >= normal.WeightUnits)
                    return Action(snapshot, plan, normal, StrategyPhase.Precision, $"fixed damage restoration effect {effect}");
            }
        }

        foreach (var plan in Prioritize(true))
        {
            if (skipped.Contains(plan.CharacteristicId) || Rune(plan.CharacteristicId, RuneTier.Normal)?.EffectId == ProspectingEffect)
                continue;

            foreach (var tier in _largestFirst)
            {
                if (Rune(plan.CharacteristicId, tier) is { } rune && snapshot.ReliquatUnits >= rune.WeightUnits && Current(plan) + rune.Bonus <= plan.NaturalMax)
                    return Action(snapshot, plan, rune, StrategyPhase.Precision, "largest affordable tier that stays within natural maximum");
            }
        }

        return new StrategyDone("DofusFM reconstruction found no remaining legal rune.");
    }

    /// <summary>Gets the runes <see cref="Choose"/> and <see cref="ChooseExo"/> may pick for the lines, whatever the item's values (D635).</summary>
    /// <remarks>
    /// Each goal is walked from nothing to its maximum: under the value DofusFM raises it to before its final pass, the tier
    /// its goal takes there, when it fits; from there, and wherever that tier does not fit, the tiers the pool left may restore
    /// within the maximum. Every goal's normal rune, and the wisdom's, are usable too: they pay for an overmage, which an
    /// item may bring in as well as a goal rune make. An exo adds its normal rune. A line of 10 of a resistance thus uses its normal
    /// rune only: its Pa and Ra runes would always go past it.
    /// </remarks>
    /// <param name="linePlans">The lines worked on.</param>
    /// <param name="catalog">The ordinary runes.</param>
    /// <param name="exoCharacteristic">The exo's characteristic, for an exo run.</param>
    /// <returns>The runes, line by line in the item's order, by tier, then the exo's, each once.</returns>
    public static IReadOnlyList<RuneDefinition> UsableRunes(IReadOnlyList<LinePlan> linePlans, IReadOnlyList<RuneDefinition> catalog, int? exoCharacteristic)
    {
        ArgumentNullException.ThrowIfNull(linePlans);
        ArgumentNullException.ThrowIfNull(catalog);

        var families = FamiliesOf(catalog);
        var plans = linePlans.OrderBy(plan => plan.Order).ToList();
        var usable = new HashSet<RuneDefinition>();

        RuneDefinition? Rune(int characteristicId, RuneTier tier)
        {
            return families.TryGetValue(characteristicId, out var family) && family.TryGetValue(tier, out var rune) ? rune : null;
        }

        foreach (var plan in plans.Where(plan => !plan.Ignored && plan.Floor > 0))
        {
            var normal = Rune(plan.CharacteristicId, RuneTier.Normal);
            var effect = families.TryGetValue(plan.CharacteristicId, out var family) ? family.Values.FirstOrDefault(rune => rune.EffectId is not null)?.EffectId : null;
            var threshold = Math.Max(MaxForOver(plan, effect), plan.Floor);

            for (var current = 0; current < Math.Max(threshold, plan.NaturalMax); current++)
            {
                if (current < threshold)
                {
                    // A tier the catalog lacks pauses the run there; one that does not fit leaves the line to the pool's pass.
                    if (Rune(plan.CharacteristicId, GoalTier(plan, current, effect)) is not { } goal)
                        continue;

                    if (FitsAt(current, plan, goal))
                    {
                        usable.Add(goal);

                        continue;
                    }
                }

                if (normal is { EffectId: { } damage } && _damage.Contains(damage))
                    usable.Add(normal);

                if (normal?.EffectId == ProspectingEffect)
                    continue;

                foreach (var tier in _largestFirst)
                {
                    if (Rune(plan.CharacteristicId, tier) is { } rune && current + rune.Bonus <= plan.NaturalMax)
                        usable.Add(rune);
                }
            }
        }

        // An overmage, made by a goal rune or brought in with the item, is paid for by a goal's normal rune, or the wisdom's for
        // one of the same effect.
        foreach (var plan in plans.Where(plan => (!plan.Ignored && plan.Floor > 0) || Rune(plan.CharacteristicId, RuneTier.Normal)?.EffectId == WisdomEffect))
        {
            if (Rune(plan.CharacteristicId, RuneTier.Normal) is { } normal)
                usable.Add(normal);
        }

        var ordered = plans.SelectMany(plan => _smallestFirst.Select(tier => Rune(plan.CharacteristicId, tier)))
            .OfType<RuneDefinition>()
            .Where(usable.Contains)
            .ToList();

        if (exoCharacteristic is { } exo && Rune(exo, RuneTier.Normal) is { } exoRune && !ordered.Contains(exoRune))
            ordered.Add(exoRune);

        return ordered;
    }

    /// <summary>Chooses the next rune of an exo: the normal rune of its characteristic, until the item has the line.</summary>
    /// <param name="snapshot">The workshop now.</param>
    /// <param name="characteristicId">The exo's characteristic.</param>
    /// <param name="catalog">The ordinary runes, of which the characteristic's normal one is applied.</param>
    /// <returns>The rune, done once the line is positive, or a pause when its rune is not at hand.</returns>
    public static StrategyDecision ChooseExo(StrategySnapshot snapshot, int characteristicId, IReadOnlyList<RuneDefinition> catalog)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentNullException.ThrowIfNull(catalog);

        var current = snapshot.ValueOf(characteristicId);

        if (current > 0)
            return new StrategyDone($"DofusFM exo characteristic {characteristicId} is positive.");

        if (catalog.FirstOrDefault(rune => rune.CharacteristicId == characteristicId && rune.Tier is RuneTier.Normal) is not { } normal)
            return new StrategyPause($"DofusFM exo characteristic {characteristicId} has no tier-zero rune.");

        if (Availability(snapshot, normal) is { } availability)
            return new StrategyPause($"DofusFM exo rune for characteristic {characteristicId} is {availability}.") { MissingRune = MissingOf(normal, availability) };

        return new StrategyAction
        {
            Snapshot = snapshot,
            CharacteristicId = characteristicId,
            RuneTemplateId = normal.TemplateId,
            RuneTier = RuneTier.Normal,
            CurrentValue = current,
            ProjectedValue = current + normal.Bonus,
            Floor = 1,
            NaturalMax = 0,
            RuneBonus = normal.Bonus,
            RuneWeightUnits = normal.WeightUnits,
            Phase = StrategyPhase.Exo,
            Reason = "DofusFM exo: normal selection exhausted; apply fixed tier-zero rune.",
            IsExo = true,
        };
    }

    /// <summary>Chooses the next rune of an overmage: the normal rune of its line, until the line reaches its target (D651).</summary>
    /// <remarks>
    /// The smallest step and the lightest rune, as an exo's: it never goes past the target, and a failure costs the least of the
    /// pool. The game refusing a rune that would take the line past 101 of weight, the others' overmages counted, the run pauses
    /// rather than send it.
    /// </remarks>
    /// <param name="snapshot">The workshop now.</param>
    /// <param name="plan">The line, its <see cref="LinePlan.Overmage"/> the target.</param>
    /// <param name="linePlans">The lines worked on, whose values past their maximum count toward the weight.</param>
    /// <param name="catalog">The ordinary runes, of which the line's normal one is applied.</param>
    /// <returns>The rune, done once the line reaches its target, or a pause when its rune is not at hand or the game would refuse it.</returns>
    public static StrategyDecision ChooseOvermage(StrategySnapshot snapshot, LinePlan plan, IReadOnlyList<LinePlan> linePlans, IReadOnlyList<RuneDefinition> catalog)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(linePlans);
        ArgumentNullException.ThrowIfNull(catalog);

        var current = snapshot.ValueOf(plan.CharacteristicId);

        if (plan.Overmage is not { } target || current >= target)
            return new StrategyDone($"DofusFM overmage of characteristic {plan.CharacteristicId} is reached.");

        if (catalog.FirstOrDefault(rune => rune.CharacteristicId == plan.CharacteristicId && rune.Tier is RuneTier.Normal) is not { } normal)
            return new StrategyPause($"DofusFM overmage characteristic {plan.CharacteristicId} has no tier-zero rune.");

        if (!Overmage.Allows(snapshot, plan, current + normal.Bonus, linePlans, catalog))
            return new StrategyPause($"DofusFM overmage of characteristic {plan.CharacteristicId} to {current + normal.Bonus} would pass {Overmage.MostWeight} of weight, which the game refuses.");

        if (Availability(snapshot, normal) is { } availability)
            return new StrategyPause($"DofusFM overmage rune for characteristic {plan.CharacteristicId} is {availability}.") { MissingRune = MissingOf(normal, availability) };

        return new StrategyAction
        {
            Snapshot = snapshot,
            CharacteristicId = plan.CharacteristicId,
            RuneTemplateId = normal.TemplateId,
            RuneTier = RuneTier.Normal,
            CurrentValue = current,
            ProjectedValue = current + normal.Bonus,
            Floor = target,
            NaturalMax = plan.NaturalMax,
            RuneBonus = normal.Bonus,
            RuneWeightUnits = normal.WeightUnits,
            Phase = StrategyPhase.Overmage,
            Reason = "DofusFM overmage: lines done, reliquat kept; apply the line's tier-zero rune.",
            IsOvermage = true,
        };
    }

    /// <summary>Gets the tier DofusFM raises a goal with, by its effect, its maximum and its value now.</summary>
    /// <param name="plan">The goal.</param>
    /// <param name="current">Its value now.</param>
    /// <param name="effectId">The effect its runes give, if known.</param>
    /// <returns>The tier.</returns>
    public static RuneTier GoalTier(LinePlan plan, int current, int? effectId)
    {
        ArgumentNullException.ThrowIfNull(plan);

        if (effectId is not { } effect)
            return RuneTier.Normal;

        if (_characteristicPower.Contains(effect))
        {
            var maximum = plan.NaturalMax;

            if (maximum > 80)
                return RuneTier.Ra;

            if (maximum is 66 or 70 or 80)
            {
                if (current < 55)
                    return RuneTier.Pa;

                if (current < 61)
                    return RuneTier.Ra;

                return maximum == 80 && current < 65 ? RuneTier.Pa : RuneTier.Ra;
            }

            if (maximum == 75)
            {
                if (current < 53)
                    return RuneTier.Pa;

                if (current < 56)
                    return RuneTier.Ra;

                return current < 60 ? RuneTier.Pa : RuneTier.Ra;
            }

            if (maximum <= 15)
                return RuneTier.Normal;

            return current < 58 ? RuneTier.Pa : RuneTier.Ra;
        }

        if (_dodgeRemovalLock.Contains(effect))
            return current > 14 ? RuneTier.Pa : RuneTier.Normal;

        if (_damage.Contains(effect) || _miscellaneous.Contains(effect) || _simpleResistance.Contains(effect))
            return current > 15 ? RuneTier.Pa : RuneTier.Normal;

        if (effect == 125)
        {
            return current switch
            {
                < 236 => RuneTier.Pa,
                < 251 => RuneTier.Ra,
                < 286 => RuneTier.Pa,
                < 301 => RuneTier.Ra,
                < 336 => RuneTier.Pa,
                _ => RuneTier.Ra,
            };
        }

        return effect is 174 or ProspectingEffect ? RuneTier.Pa : RuneTier.Normal;
    }

    /// <summary>Gets the value under which DofusFM still raises a goal before its final pass, by its effect and maximum.</summary>
    /// <param name="plan">The goal.</param>
    /// <param name="effectId">The effect its runes give, if known.</param>
    /// <returns>The threshold.</returns>
    public static int MaxForOver(LinePlan plan, int? effectId)
    {
        ArgumentNullException.ThrowIfNull(plan);

        var maximum = plan.NaturalMax;
        var goal = plan.Floor;

        switch (effectId)
        {
            case 125:
                return maximum switch
                {
                    250 => 235,
                    300 => 236,
                    350 => 286,
                    400 => 336,
                    _ => goal - 15,
                };
            case 174:
                return maximum switch
                {
                    200 => 171,
                    300 => 271,
                    400 => 371,
                    500 => 471,
                    600 => 571,
                    700 => 600,
                    _ => goal - 15,
                };
            case { } effect when _characteristicPower.Contains(effect) || effect == ProspectingEffect:
                return maximum switch
                {
                    80 or 90 or 100 => maximum - 19,
                    70 => 58,
                    75 => 60,
                    < 61 => goal,
                    _ => goal - 3,
                };
            case { } effect when _dodgeRemovalLock.Contains(effect) || _percentResistance.Contains(effect) || _percentBonus.Contains(effect) || _miscellaneous.Contains(effect):
                return goal - 1;
            case { } effect when _damage.Contains(effect):
                return maximum > 15 ? goal - 3 : goal - 1;
            case { } effect when _simpleResistance.Contains(effect):
                return maximum > 14 ? goal - 2 : goal - 1;
            default:
                return goal;
        }
    }

    // The catalog's runes by characteristic, then tier.
    private static Dictionary<int, Dictionary<RuneTier, RuneDefinition>> FamiliesOf(IReadOnlyList<RuneDefinition> catalog)
    {
        var families = new Dictionary<int, Dictionary<RuneTier, RuneDefinition>>();

        foreach (var rune in catalog)
        {
            if (!families.TryGetValue(rune.CharacteristicId, out var family))
                families[rune.CharacteristicId] = family = [];

            family[rune.Tier] = rune;
        }

        return families;
    }

    // Whether a rune may be applied to a line at a value: within its maximum, or past it by at most 101 of weight.
    private static bool FitsAt(int current, LinePlan plan, RuneDefinition rune)
    {
        var projected = current + rune.Bonus;

        return projected <= plan.NaturalMax || (long)projected * rune.WeightUnits <= (long)OverweightUnits * rune.Bonus;
    }

    // A rune's stack at hand: none when exactly one holds some, else whether none or several do.
    private static string? Availability(StrategySnapshot snapshot, RuneDefinition rune)
    {
        var stacks = snapshot.LiveRunes.Count(live => live.TemplateId == rune.TemplateId && live.Quantity > 0);

        return stacks switch
        {
            1 => null,
            0 => Unavailable,
            _ => "ambiguous",
        };
    }

    // A rune held by several stacks is not lacking: only one held by none is.
    private static int? MissingOf(RuneDefinition rune, string availability)
    {
        return availability is Unavailable ? rune.TemplateId : null;
    }

    private static StrategyDecision Action(StrategySnapshot snapshot, LinePlan plan, RuneDefinition? rune, StrategyPhase phase, string reason)
    {
        if (rune is null)
            return new StrategyPause($"DofusFM reconstruction requested a missing rune tier for characteristic {plan.CharacteristicId}.");

        if (Availability(snapshot, rune) is { } availability)
            return new StrategyPause($"DofusFM reconstruction selected the {TierName(rune.Tier)} rune for characteristic {plan.CharacteristicId}, but its live stack is {availability}.") { MissingRune = MissingOf(rune, availability) };

        var current = snapshot.ValueOf(plan.CharacteristicId);

        return new StrategyAction
        {
            Snapshot = snapshot,
            CharacteristicId = plan.CharacteristicId,
            RuneTemplateId = rune.TemplateId,
            RuneTier = rune.Tier,
            CurrentValue = current,
            ProjectedValue = current + rune.Bonus,
            Floor = plan.Floor,
            NaturalMax = plan.NaturalMax,
            RuneBonus = rune.Bonus,
            RuneWeightUnits = rune.WeightUnits,
            Phase = phase,
            Reason = $"DofusFM reconstruction: {reason}",
        };
    }

    private static string TierName(RuneTier tier)
    {
        return tier switch
        {
            RuneTier.Pa => "pa",
            RuneTier.Ra => "ra",
            _ => "normal",
        };
    }
}
