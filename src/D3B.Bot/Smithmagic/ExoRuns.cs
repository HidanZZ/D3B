using System.Collections.Concurrent;

namespace D3B.Bot.Smithmagic;

/// <summary>Every exo run of the host's bots, which the chance an exo rune takes is measured on, item by item and characteristic by characteristic (D632).</summary>
/// <remarks>
/// One per host, which <see cref="SmithmagicActivity"/> records each run in as it goes and D3B's database keeps from one run
/// of the app to the next. Safe across threads.
/// </remarks>
public sealed class ExoRuns
{
    private readonly ConcurrentDictionary<Guid, ExoRun> _runs = new();
    private int _version;

    /// <summary>Gets how many runs are known.</summary>
    public int Count => _runs.Count;

    /// <summary>Gets a number that changes each time a run is recorded, so that a page knows to read the rates again.</summary>
    public int Version => Volatile.Read(ref _version);

    /// <summary>Raised with the run when one is recorded, not when one is remembered (<see cref="Remember"/>).</summary>
    /// <remarks>Raised on the thread that recorded it, a bot's loop: a handler must not wait.</remarks>
    public event Action<ExoRun>? Recorded;

    /// <summary>Takes back a run recorded before, such as what the database kept, without raising <see cref="Recorded"/>.</summary>
    /// <param name="run">The run.</param>
    public void Remember(ExoRun run)
    {
        ArgumentNullException.ThrowIfNull(run);

        _runs[run.Id] = run;
    }

    /// <summary>Records a run as it is now, replacing what was recorded of it.</summary>
    /// <param name="run">The run.</param>
    public void Record(ExoRun run)
    {
        ArgumentNullException.ThrowIfNull(run);

        _runs[run.Id] = run;
        Interlocked.Increment(ref _version);
        Recorded?.Invoke(run);
    }

    /// <summary>Finds a run.</summary>
    /// <param name="id">Its id.</param>
    /// <returns>The run, or <see langword="null"/> when none is known.</returns>
    public ExoRun? Find(Guid id)
    {
        return _runs.TryGetValue(id, out var run) ? run : null;
    }

    /// <summary>Gets what the runs of an item and a characteristic gave.</summary>
    /// <param name="itemId">The item.</param>
    /// <param name="characteristic">The exo's characteristic.</param>
    /// <returns>Their sum, or <see langword="null"/> when none passed an exo rune.</returns>
    public ExoRate? RateOf(int itemId, int characteristic)
    {
        var runs = 0;
        var attempts = 0;
        var successes = 0;

        foreach (var run in _runs.Values)
        {
            if (run.ItemId != itemId || run.Characteristic != characteristic || run.Attempts <= 0)
                continue;

            runs++;
            attempts += run.Attempts;
            successes += run.Success ? 1 : 0;
        }

        return runs > 0 ? new ExoRate(runs, attempts, successes) : null;
    }
}
