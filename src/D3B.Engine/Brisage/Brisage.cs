using System.Collections.Immutable;

namespace D3B.Engine.Brisage;

/// <summary>The runes breaking an item gives and what they are worth, without focus and with a focus on each line (D686).</summary>
/// <remarks>
/// Ported from the owner's earlier tool, <c>rune_revenue.py</c> and <c>batch_brisage.py</c>, operation by operation and in
/// their order, so that the same item, coefficient and prices give the same kamas to the unit.
/// </remarks>
public static class Brisage
{
    /// <summary>The break-even coefficient above which an item is not worth listing: no item is broken at a coefficient that high.</summary>
    public const int MaxBreakEvenCoefficient = 4000;

    /// <summary>Gets a line's roll's bounds: its first and its other, or its first twice for a line of one value.</summary>
    /// <param name="from">The first bound.</param>
    /// <param name="to">The other, 0 for a line of one value.</param>
    /// <returns>The bounds.</returns>
    public static (int Minimum, int Maximum) JetRange(int from, int to)
    {
        return (from, to == 0 ? from : to);
    }

    /// <summary>Gets the roll read when none is given: the middle of the bounds, rounded half up.</summary>
    /// <param name="from">The first bound.</param>
    /// <param name="to">The other, 0 for a line of one value.</param>
    /// <returns>The roll.</returns>
    public static int DefaultJet(int from, int to)
    {
        var (minimum, maximum) = JetRange(from, to);

        return (int)Math.Floor(((minimum + maximum) / 2.0) + 0.5);
    }

    /// <summary>Gets a line's factor: 3 × jet × weight × level ÷ (200 × value) + 1, and for a malus 3 × jet ÷ (200 × value) + 1.</summary>
    /// <param name="jet">The roll.</param>
    /// <param name="runeWeight">The rune's weight.</param>
    /// <param name="itemLevel">The item's level.</param>
    /// <param name="runeValue">The rune's bonus.</param>
    /// <returns>The factor.</returns>
    public static double RuneFactor(int jet, double runeWeight, int itemLevel, double runeValue)
    {
        if (jet < 0)
            return (3.0 * jet / (200 * runeValue)) + 1;

        return (3.0 * jet * runeWeight * itemLevel / (200 * runeValue)) + 1;
    }

    /// <summary>Gets what breaking an item brings, without focus and with a focus on each of its lines.</summary>
    /// <param name="effects">The item's lines, exos included.</param>
    /// <param name="itemLevel">The item's level.</param>
    /// <param name="coefficient">The item's coefficient, in percent.</param>
    /// <param name="jets">The roll of each line, in their order; a line past their end reads its <see cref="DefaultJet"/>.</param>
    /// <param name="runePrices">Each rune's price, by its item.</param>
    /// <param name="rounding">How the runes are counted.</param>
    /// <returns>The revenue.</returns>
    /// <exception cref="ArgumentException">A line's rune has no price.</exception>
    public static BrisageRevenue Revenue(IReadOnlyList<BrisageEffect> effects, int itemLevel, double coefficient, IReadOnlyList<int>? jets, IReadOnlyDictionary<int, double> runePrices, RuneRounding rounding = RuneRounding.Default)
    {
        ArgumentNullException.ThrowIfNull(effects);
        ArgumentNullException.ThrowIfNull(runePrices);

        var selected = new int[effects.Count];
        var factors = new double[effects.Count];

        for (var index = 0; index < effects.Count; index++)
        {
            var effect = effects[index];

            selected[index] = jets is not null && index < jets.Count ? jets[index] : DefaultJet(effect.From, effect.To);
            factors[index] = RuneFactor(selected[index], effect.Rune.Weight, itemLevel, effect.Rune.Value);
        }

        // Summed from 0 in the lines' order, as Python's sum does: another order may differ in the last bit.
        var sum = 0.0;

        foreach (var factor in factors)
            sum += factor;

        var halfFocusTotal = sum * 0.5;
        var lines = ImmutableArray.CreateBuilder<BrisageLine>(effects.Count);
        long totalWithoutFocus = 0;
        var exoRevenueTotal = 0.0;

        for (var index = 0; index < effects.Count; index++)
        {
            var effect = effects[index];
            var jet = selected[index];
            var factor = factors[index];

            if (!runePrices.TryGetValue(effect.Rune.RuneId, out var runePrice))
                throw new ArgumentException($"Missing price for {effect.Rune.French}.", nameof(runePrices));

            var withoutQuantity = Round(jet >= 0 ? factor * coefficient / 100 / effect.Rune.Weight : 0, rounding);
            var rawWithoutRevenue = withoutQuantity * runePrice;
            var withoutRevenue = Kamas(rawWithoutRevenue);

            // An exo's runes are summed before they are rounded, as the tool did, only when they are counted as a fraction.
            if (effect.IsExo && rounding is RuneRounding.Default)
                exoRevenueTotal += rawWithoutRevenue;
            else
                totalWithoutFocus += withoutRevenue;

            double? focusedQuantity = null;
            long? focusedRevenue = null;

            if (jet >= 0 && effect.CharacteristicId != BrisageRunes.HuntingCharacteristicId && !effect.IsExo)
            {
                var focusFactor = halfFocusTotal + (factor * 0.5);
                var quantity = Round(focusFactor * coefficient / 100 / effect.Rune.Weight, rounding);

                focusedQuantity = quantity;
                focusedRevenue = Kamas(quantity * runePrice);
            }

            lines.Add(new BrisageLine(effect, jet, factor, runePrice, withoutQuantity, withoutRevenue, focusedQuantity, focusedRevenue));
        }

        totalWithoutFocus += Kamas(exoRevenueTotal);

        var bestRevenue = totalWithoutFocus;
        BrisageLine? bestFocus = null;

        foreach (var line in lines)
        {
            if (line.FocusedRevenue is { } focused && focused > bestRevenue)
            {
                bestRevenue = focused;
                bestFocus = line;
            }
        }

        return new BrisageRevenue(lines.MoveToImmutable(), totalWithoutFocus, bestRevenue, bestFocus);
    }

    /// <summary>Gets what breaking earns against a cost: the profit, the return and the break-even coefficient.</summary>
    /// <param name="bestRevenue">The best revenue.</param>
    /// <param name="cost">What the item cost.</param>
    /// <param name="coefficient">The item's coefficient, in percent.</param>
    /// <returns>The profit.</returns>
    public static BrisageProfit Profit(long bestRevenue, long cost, double coefficient)
    {
        var profit = bestRevenue - cost;
        double? roi = cost != 0 ? (double)profit / cost * 100 : null;
        double? breakEven = bestRevenue != 0 ? coefficient * cost / bestRevenue : null;

        return new BrisageProfit(profit, roi, breakEven);
    }

    /// <summary>Tells whether an item's break-even coefficient is low enough to list it: unknown or at most <see cref="MaxBreakEvenCoefficient"/>.</summary>
    /// <param name="breakEvenCoefficient">The break-even coefficient.</param>
    /// <returns>Whether it is.</returns>
    public static bool WithinBreakEvenLimit(double? breakEvenCoefficient)
    {
        return breakEvenCoefficient is not { } value || value <= MaxBreakEvenCoefficient;
    }

    /// <summary>Rounds kamas half up, as the tool's <c>floor(value + 0.5)</c>.</summary>
    /// <param name="value">The kamas.</param>
    /// <returns>The whole kamas.</returns>
    public static long Kamas(double value)
    {
        return (long)Math.Floor(value + 0.5);
    }

    private static double Round(double quantity, RuneRounding rounding)
    {
        return rounding switch
        {
            RuneRounding.Floor => Math.Floor(quantity),
            RuneRounding.Ceil => Math.Ceiling(quantity),
            _ => quantity,
        };
    }
}
