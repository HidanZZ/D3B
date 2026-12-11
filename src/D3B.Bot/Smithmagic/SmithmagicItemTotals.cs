using System.Collections.Immutable;

namespace D3B.Bot.Smithmagic;

/// <summary>One object's place in <see cref="SmithmagicItems"/>: its uid in the bag and the item it is (D641).</summary>
/// <param name="Uid">The object's uid, which the server keeps while it goes from the bag to the workshop and back.</param>
/// <param name="ItemId">The item, as the client's tables number it, so that a uid seen on another server is never mistaken for it.</param>
public readonly record struct SmithmagicItemKey(int Uid, int ItemId);

/// <summary>What one rune did to an object over its runs: how many were passed and their kamas (D641).</summary>
/// <param name="Count">The runes passed.</param>
/// <param name="Kamas">Their kamas, at the marketplace's prices known as each was passed.</param>
public readonly record struct SmithmagicRuneTotal(int Count, long Kamas);

/// <summary>Everything the runs of the smithmagic activity did to one object, run after run, until the player sets it back to zero (D641).</summary>
/// <remarks>
/// A run stopped by an error and started again on the same object goes on with these, rune after rune; another object of the
/// same item has its own. Its exo figures are those of its exo runs (<see cref="ExoRuns"/>), counted once each.
/// </remarks>
public sealed record SmithmagicItemTotals
{
    /// <summary>Gets the object.</summary>
    public required SmithmagicItemKey Key { get; init; }

    /// <summary>Gets each rune passed, by its item, with its kamas.</summary>
    public ImmutableDictionary<int, SmithmagicRuneTotal> Runes { get; init; } = ImmutableDictionary<int, SmithmagicRuneTotal>.Empty;

    /// <summary>Gets the runes passed that the critical success took.</summary>
    public int Criticals { get; init; }

    /// <summary>Gets the runes passed that the neutral success took.</summary>
    public int Neutrals { get; init; }

    /// <summary>Gets the runes passed that failed.</summary>
    public int Failures { get; init; }

    /// <summary>Gets the kamas of the runes passed, at the prices known as each was passed.</summary>
    public long KamasSpent { get; init; }

    /// <summary>Gets the runes passed of no price known.</summary>
    public int Unpriced { get; init; }

    /// <summary>Gets the exo runes passed.</summary>
    public int ExoAttempts { get; init; }

    /// <summary>Gets the kamas of the object's exo runs, each counted from its first rune, as <see cref="ExoRun.Kamas"/> counts them.</summary>
    public long ExoKamas { get; init; }

    /// <summary>Gets the exo run the object is in, which a run started again on it goes on with, if any.</summary>
    public Guid? ExoRunId { get; init; }

    /// <summary>Gets the time spent forging it: between the runes of each run, not between runs.</summary>
    public TimeSpan Duration { get; init; }

    /// <summary>Gets when its first rune was passed.</summary>
    public required DateTimeOffset FirstAt { get; init; }

    /// <summary>Gets when its last rune was passed.</summary>
    public required DateTimeOffset LastAt { get; init; }

    /// <summary>Gets how many runes were passed.</summary>
    public int Count => Criticals + Neutrals + Failures;

    /// <summary>Adds a rune passed.</summary>
    /// <param name="step">The rune and what it did.</param>
    /// <param name="spent">The time since the run's last rune, none for its first.</param>
    /// <param name="exo">The exo runes and kamas it added to the object's exo run, and that run, if it is in one.</param>
    /// <returns>The totals with it.</returns>
    public SmithmagicItemTotals With(SmithmagicStep step, TimeSpan spent, (int Attempts, long Kamas, Guid Run)? exo)
    {
        ArgumentNullException.ThrowIfNull(step);

        var rune = Runes.GetValueOrDefault(step.Rune);

        return this with
        {
            Runes = Runes.SetItem(step.Rune, new SmithmagicRuneTotal(rune.Count + 1, rune.Kamas + (step.Price ?? 0))),
            Criticals = Criticals + (step.Outcome is ForgeOutcome.SC ? 1 : 0),
            Neutrals = Neutrals + (step.Outcome is ForgeOutcome.SN ? 1 : 0),
            Failures = Failures + (step.Outcome is ForgeOutcome.EC ? 1 : 0),
            KamasSpent = KamasSpent + (step.Price ?? 0),
            Unpriced = Unpriced + (step.Price is null ? 1 : 0),
            ExoAttempts = ExoAttempts + (exo?.Attempts ?? 0),
            ExoKamas = ExoKamas + (exo?.Kamas ?? 0),
            ExoRunId = exo?.Run ?? ExoRunId,
            Duration = Duration + (spent > TimeSpan.Zero ? spent : TimeSpan.Zero),
            LastAt = step.At,
        };
    }
}
