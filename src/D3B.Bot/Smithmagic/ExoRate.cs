namespace D3B.Bot.Smithmagic;

/// <summary>What the exo runs of an item and a characteristic gave: how many, how many exo runes they passed, and how many took (D618).</summary>
/// <param name="Runs">The runs.</param>
/// <param name="Attempts">Their exo runes.</param>
/// <param name="Successes">The runs whose exo took.</param>
public readonly record struct ExoRate(int Runs, int Attempts, int Successes)
{
    /// <summary>The chance an exo rune takes, as a fraction, before any run is recorded: 1 %, as the owner reckons it.</summary>
    public const double DefaultChance = 0.01;

    /// <summary>Gets the chance an exo rune takes, as these runs measured it.</summary>
    /// <param name="fallback">The chance assumed of no run, as a fraction.</param>
    /// <returns>
    /// The exos taken over the runes passed; of runes passed and none taken, at most one over one rune more than were
    /// passed, so that a few failures never make it 0; the fallback of no rune passed.
    /// </returns>
    public double ChanceOf(double fallback)
    {
        if (Attempts <= 0)
            return fallback;

        return Successes > 0 ? Math.Min(1, Successes / (double)Attempts) : Math.Min(fallback, 1d / (Attempts + 1));
    }
}
