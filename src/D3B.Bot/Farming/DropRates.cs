using D3B.Data.Monsters;

namespace D3B.Bot.Farming;

/// <summary>The chance a fight drops an item, as the game's tables give it and the character's prospecting raises it (D625).</summary>
/// <remarks>
/// The tables give each drop a percentage by grade and a prospecting threshold. A character whose prospecting is under the
/// threshold never gets it; else its chance is the percentage times prospecting over 100, times the bonus, at most certain.
/// </remarks>
public static class DropRates
{
    /// <summary>Gets a drop's percentage at a grade.</summary>
    /// <param name="drop">The drop.</param>
    /// <param name="grade">The grade, 1 first, the drop's last for one above it; <see langword="null"/> for the average of its grades.</param>
    /// <returns>The percentage, 0 when the tables give none.</returns>
    public static double PercentOf(MonsterDrop drop, int? grade)
    {
        ArgumentNullException.ThrowIfNull(drop);

        var percents = drop.PercentByGrade;

        if (percents.Count == 0)
            return 0;

        return grade is { } chosen ? percents[Math.Clamp(chosen, 1, percents.Count) - 1] : percents.Average();
    }

    /// <summary>Gets the chance one fight drops an item.</summary>
    /// <param name="percent">The drop's percentage.</param>
    /// <param name="prospecting">The character's prospecting.</param>
    /// <param name="bonusPercent">The bonus to drops, in percent.</param>
    /// <param name="threshold">The prospecting the drop needs.</param>
    /// <returns>min(1, percent / 100 × prospecting / 100 × (1 + bonus / 100)), 0 under the threshold.</returns>
    public static double Chance(double percent, int prospecting, double bonusPercent, int threshold)
    {
        if (prospecting < threshold || percent <= 0 || prospecting <= 0)
            return 0;

        return Math.Min(1, percent / 100 * prospecting / 100 * (1 + (Math.Max(-100, bonusPercent) / 100)));
    }

    /// <summary>Gets how many of an item a number of fights drops on average.</summary>
    /// <param name="chance">The chance of one fight.</param>
    /// <param name="fights">The fights.</param>
    /// <param name="maxPerFight">The most one fight drops, 0 for no bound.</param>
    /// <returns>fights × chance, at most fights × the bound.</returns>
    public static double Expected(double chance, int fights, int maxPerFight)
    {
        var expected = fights * chance;

        return maxPerFight > 0 ? Math.Min(expected, (double)fights * maxPerFight) : expected;
    }
}
