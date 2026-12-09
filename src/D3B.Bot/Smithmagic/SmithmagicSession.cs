using System.Collections.Immutable;
using D3B.Bot.Market;

namespace D3B.Bot.Smithmagic;

/// <summary>What a smithmagic run did so far: its runes by item and by outcome, the kamas they cost, its latest runes and magic pools, its purchases and restock, and why it ended (D618, D619).</summary>
/// <remarks>
/// The activity replaces it whole after each rune, from the thread that runs it, and the app reads it every 250 ms, as the
/// activity's report (D131): it is immutable. A rune's cost is its marketplace price as known when its result came; a rune of
/// no known price costs nothing and is counted apart, so that the kamas said are never more than were spent.
/// </remarks>
public sealed record SmithmagicSession
{
    /// <summary>How many of the latest runes the session keeps.</summary>
    public const int StepsKept = 50;

    /// <summary>How many of the latest magic pools the session keeps.</summary>
    public const int PoolsKept = 60;

    /// <summary>Gets the item forged last, if a rune was passed.</summary>
    public int? ItemId { get; init; }

    /// <summary>Gets the uid of the object forged last, whose totals <see cref="SmithmagicItems"/> keeps, if a rune was passed (D639).</summary>
    public int? ItemUid { get; init; }

    /// <summary>Gets when the first rune's result came.</summary>
    public DateTimeOffset? FirstAt { get; init; }

    /// <summary>Gets when the last rune's result came.</summary>
    public DateTimeOffset? LastAt { get; init; }

    /// <summary>Gets how many of each rune were passed, by the rune's item.</summary>
    public ImmutableDictionary<int, int> RunesUsed { get; init; } = ImmutableDictionary<int, int>.Empty;

    /// <summary>Gets how many runes landed and nothing else moved.</summary>
    public int Criticals { get; init; }

    /// <summary>Gets how many runes landed, paid for by another line or the magic pool.</summary>
    public int Neutrals { get; init; }

    /// <summary>Gets how many runes did not land.</summary>
    public int Failures { get; init; }

    /// <summary>Gets the kamas the runes of a known price cost.</summary>
    public long KamasSpent { get; init; }

    /// <summary>Gets how many runes had no known price.</summary>
    public int Unpriced { get; init; }

    /// <summary>Gets the latest runes, the newest first, <see cref="StepsKept"/> at most.</summary>
    public ImmutableArray<SmithmagicStep> Steps { get; init; } = [];

    /// <summary>Gets the magic pool after each of the latest runes, the oldest first, <see cref="PoolsKept"/> at most, in hundredths of weight.</summary>
    public ImmutableArray<int> Pools { get; init; } = [];

    /// <summary>Gets why the run ended, if it ended of itself.</summary>
    public SmithmagicEnd? End { get; init; }

    /// <summary>Gets the line the end names: the exo found or the line that dropped.</summary>
    public int? EndCharacteristic { get; init; }

    /// <summary>Gets the lots of runes the run bought, the newest first (D619).</summary>
    public ImmutableArray<SmithmagicPurchase> Purchases { get; init; } = [];

    /// <summary>Gets the kamas the run's purchases cost, apart from <see cref="KamasSpent"/>, the runes used at their prices.</summary>
    public long KamasBought { get; init; }

    /// <summary>Gets the trip to the runes' marketplace as it goes, a restock's or a price trip's, if one goes on (D620).</summary>
    public MarketTripStep? Trip { get; init; }

    /// <summary>Gets why a restock ended the run, when it did.</summary>
    public RestockEnd? RestockEnd { get; init; }

    /// <summary>Gets the rune the restock's end names, if any.</summary>
    public int? RestockRune { get; init; }

    /// <summary>Gets why a price trip ended the run, when it did (D620).</summary>
    public MarketTripEnd? PricesEnd { get; init; }

    /// <summary>Gets where the walk to a workshop stands, if one goes on, before a run started from a saved setup (D621).</summary>
    public WorkshopPhase? Workshop { get; init; }

    /// <summary>Gets why the walk to a workshop ended the run, when it did.</summary>
    public WorkshopEnd? WorkshopEnd { get; init; }

    /// <summary>Gets how many exo runes the exo run passed on the object in the workshop, its first included (D635).</summary>
    public int ExoAttempts { get; init; }

    /// <summary>Gets the kamas the runes of the exo run on the object cost so far at their prices, its lines' runes before the first exo rune included (D630, D635).</summary>
    public long ExoKamas { get; init; }

    /// <summary>Gets how many runes were passed.</summary>
    public int Runes => Criticals + Neutrals + Failures;

    /// <summary>Gets the session with one more rune.</summary>
    /// <param name="itemId">The item it was passed on.</param>
    /// <param name="step">The rune.</param>
    /// <returns>The session.</returns>
    public SmithmagicSession With(int itemId, SmithmagicStep step)
    {
        ArgumentNullException.ThrowIfNull(step);

        return this with
        {
            ItemId = itemId,
            FirstAt = FirstAt ?? step.At,
            LastAt = step.At,
            RunesUsed = RunesUsed.SetItem(step.Rune, RunesUsed.GetValueOrDefault(step.Rune) + 1),
            Criticals = Criticals + (step.Outcome is ForgeOutcome.SC ? 1 : 0),
            Neutrals = Neutrals + (step.Outcome is ForgeOutcome.SN ? 1 : 0),
            Failures = Failures + (step.Outcome is ForgeOutcome.EC ? 1 : 0),
            KamasSpent = KamasSpent + (step.Price ?? 0),
            Unpriced = Unpriced + (step.Price is null ? 1 : 0),
            Steps = [step, .. Steps.Take(StepsKept - 1)],
            Pools = [.. Pools.Skip(Math.Max(0, Pools.Length - (PoolsKept - 1))), step.Pool],
        };
    }

    /// <summary>Gets the session with one more lot bought.</summary>
    /// <param name="purchase">The lot.</param>
    /// <returns>The session.</returns>
    public SmithmagicSession With(SmithmagicPurchase purchase)
    {
        ArgumentNullException.ThrowIfNull(purchase);

        return this with { Purchases = [purchase, .. Purchases], KamasBought = KamasBought + purchase.Paid };
    }
}
