using System.Collections.Immutable;

namespace D3B.Engine.Brisage;

/// <summary>A listed object bought to be broken: its price, what breaking it brings, and why that could not be reckoned (D686).</summary>
/// <param name="OfferPrice">The object's price.</param>
/// <param name="Calculation">What breaking it brings, none when a problem stopped the reckoning.</param>
/// <param name="Problems">What stopped it, each once, in the order met.</param>
public sealed record BrisageOpportunity(long OfferPrice, BrisageRevenue? Calculation, ImmutableArray<OpportunityProblem> Problems)
{
    /// <summary>The effect ids of a weapon's damage lines, which give no rune.</summary>
    public const int FirstWeaponDamageEffectId = 91;

    /// <summary>The last of them.</summary>
    public const int LastWeaponDamageEffectId = 100;

    /// <summary>Gets what breaking it brings at its best.</summary>
    public long? Revenue => Calculation?.BestRevenue;

    /// <summary>Gets the revenue less the price.</summary>
    public long? Profit => Revenue is { } revenue ? revenue - OfferPrice : null;

    /// <summary>Gets the profit over the price, in percent.</summary>
    public double? Roi => Profit is { } profit ? (double)profit / OfferPrice * 100 : null;

    /// <summary>Gets the cheapest objects, by price, those of one price in their order.</summary>
    /// <typeparam name="T">The objects' type.</typeparam>
    /// <param name="offers">The objects.</param>
    /// <param name="priceOf">An object's price.</param>
    /// <param name="limit">How many to keep.</param>
    /// <returns>The cheapest.</returns>
    public static IReadOnlyList<T> Cheapest<T>(IEnumerable<T> offers, Func<T, long> priceOf, int limit = 3)
    {
        return [.. offers.OrderBy(priceOf).Take(limit)];
    }

    /// <summary>Reckons what breaking a listed object brings, its lines read as they are rolled, as the tool's <c>calculate_market_opportunity</c>.</summary>
    /// <param name="itemLevel">The item's level.</param>
    /// <param name="naturalCharacteristicIds">The characteristics of the item's own lines: another is an exo.</param>
    /// <param name="offerPrice">The object's price.</param>
    /// <param name="lines">Its lines.</param>
    /// <param name="runePrices">Each rune's price, by its item.</param>
    /// <param name="coefficient">The item's coefficient, in percent, unknown as <see langword="null"/>.</param>
    /// <param name="rounding">How the runes are counted.</param>
    /// <returns>The opportunity.</returns>
    public static BrisageOpportunity Of(int itemLevel, IReadOnlySet<int> naturalCharacteristicIds, long offerPrice, IEnumerable<OfferLine> lines, IReadOnlyDictionary<int, double> runePrices, double? coefficient, RuneRounding rounding = RuneRounding.Default)
    {
        ArgumentNullException.ThrowIfNull(naturalCharacteristicIds);
        ArgumentNullException.ThrowIfNull(lines);
        ArgumentNullException.ThrowIfNull(runePrices);

        var problems = new List<OpportunityProblem>();
        var effects = new List<BrisageEffect>();

        void Problem(OpportunityProblem problem)
        {
            if (!problems.Contains(problem))
                problems.Add(problem);
        }

        foreach (var line in lines)
        {
            if (line.CharacteristicId is not { } characteristicId)
            {
                Problem(OpportunityProblem.MissingEffectMetadata);

                continue;
            }

            int? value;

            if (characteristicId == 0)
            {
                if (line.EffectId == BrisageRunes.HuntingEffectId)
                {
                    characteristicId = BrisageRunes.HuntingCharacteristicId;
                    value = 1;
                }
                else if (line.EffectId is >= FirstWeaponDamageEffectId and <= LastWeaponDamageEffectId)
                {
                    continue;
                }
                else
                {
                    Problem(OpportunityProblem.UnmappedEffect);

                    continue;
                }
            }
            else
            {
                value = line.Value;
            }

            if (value is not { } listed)
            {
                Problem(OpportunityProblem.MissingValue);

                continue;
            }

            if (BrisageRunes.Of(characteristicId) is not { } rune)
            {
                Problem(OpportunityProblem.MissingRune);

                continue;
            }

            if (!runePrices.ContainsKey(rune.RuneId))
            {
                Problem(OpportunityProblem.MissingRunePrice);

                continue;
            }

            var jet = line.IsNegative ? -listed : listed;

            effects.Add(new BrisageEffect(characteristicId, jet, jet, rune, !naturalCharacteristicIds.Contains(characteristicId)));
        }

        if (coefficient is null)
            Problem(OpportunityProblem.MissingCoefficient);

        if (effects.Count == 0 && problems.Count == 0)
            Problem(OpportunityProblem.NoRuneEffects);

        var calculation = problems.Count == 0 ? Brisage.Revenue(effects, itemLevel, coefficient!.Value, [.. effects.Select(effect => effect.From)], runePrices, rounding) : null;

        return new BrisageOpportunity(offerPrice, calculation, [.. problems]);
    }
}
