using System.Collections.Concurrent;

namespace D3B.Bot.Smithmagic;

/// <summary>What the smithmagic runs did to each object, by its uid, which a run started again on the same object goes on with (D641).</summary>
/// <remarks>
/// One per host, which <see cref="SmithmagicActivity"/> adds each rune to as it is passed and D3B's database keeps from one run
/// of the app to the next. Safe across threads.
/// </remarks>
public sealed class SmithmagicItems
{
    private readonly ConcurrentDictionary<SmithmagicItemKey, SmithmagicItemTotals> _items = new();
    private int _version;

    /// <summary>Gets how many objects are known.</summary>
    public int Count => _items.Count;

    /// <summary>Gets a number that changes each time an object's totals change, so that a page knows to read them again.</summary>
    public int Version => Volatile.Read(ref _version);

    /// <summary>Raised with the object when its totals change or are set back to zero, not when they are remembered (<see cref="Remember"/>).</summary>
    /// <remarks>Raised on the thread that changed them, a bot's loop or the app's: a handler must not wait.</remarks>
    public event Action<SmithmagicItemKey>? Changed;

    /// <summary>Takes back an object's totals, such as what the database kept, without raising <see cref="Changed"/>.</summary>
    /// <param name="totals">The totals.</param>
    public void Remember(SmithmagicItemTotals totals)
    {
        ArgumentNullException.ThrowIfNull(totals);

        _items[totals.Key] = totals;
    }

    /// <summary>Finds an object's totals.</summary>
    /// <param name="key">The object.</param>
    /// <returns>Its totals, or <see langword="null"/> when no rune was passed on it since it was last set back to zero.</returns>
    public SmithmagicItemTotals? Find(SmithmagicItemKey key)
    {
        return _items.TryGetValue(key, out var totals) ? totals : null;
    }

    /// <summary>Adds a rune passed on an object.</summary>
    /// <param name="key">The object.</param>
    /// <param name="step">The rune and what it did.</param>
    /// <param name="spent">The time since the run's last rune, none for its first.</param>
    /// <param name="exo">The exo runes and kamas it added to the object's exo run, and that run, if it is in one.</param>
    /// <returns>The object's totals with it.</returns>
    public SmithmagicItemTotals Add(SmithmagicItemKey key, SmithmagicStep step, TimeSpan spent, (int Attempts, long Kamas, Guid Run)? exo)
    {
        ArgumentNullException.ThrowIfNull(step);

        var totals = _items.AddOrUpdate(
            key,
            static (key, added) => new SmithmagicItemTotals { Key = key, FirstAt = added.Step.At, LastAt = added.Step.At }.With(added.Step, TimeSpan.Zero, added.Exo),
            static (_, known, added) => known.With(added.Step, added.Spent, added.Exo),
            (Step: step, Spent: spent, Exo: exo));

        Interlocked.Increment(ref _version);
        Changed?.Invoke(key);

        return totals;
    }

    /// <summary>Sets an object's totals back to zero, as the player asks: its next rune starts them again, and its exo run anew.</summary>
    /// <param name="key">The object.</param>
    /// <remarks>The exo runs stay in <see cref="ExoRuns"/>, which measure the chance an exo rune takes.</remarks>
    public void Reset(SmithmagicItemKey key)
    {
        if (!_items.TryRemove(key, out _))
            return;

        Interlocked.Increment(ref _version);
        Changed?.Invoke(key);
    }
}
