using System.Collections.Concurrent;
using System.Collections.Frozen;

namespace D3B.Bot.Movement;

/// <summary>The server's static criteria (<c>Sc</c>) the host's characters were seen past, by id, and when last: those met lately open their doors (D677).</summary>
/// <remarks>
/// <para>
/// The server alone answers a static criterion; the client counts every one as met and leaves the server to refuse. Some
/// hold the doors of a season's island, such as <c>Sc=996</c> Île de Nowel's: a character seen in an area every way into
/// which requires one (<see cref="Engine.World.WorldPathfinder.StaticCriteriaPast"/>) got past it, so it was met then.
/// It is taken as met for <see cref="Remembered"/> after, and forgotten at once when the server refuses a door that requires it.
/// </para>
/// <para>
/// One per host, which <see cref="Runtime.Bots"/> holds and every bot teaches as it enters a map, and D3B's database keeps
/// from one run to the next: a season is the server's, the same for every character. Safe across threads.
/// </para>
/// </remarks>
public sealed class StaticCriteria
{
    /// <summary>How long a criterion seen met counts as met: a week, a season's event lasting weeks, and a refusal forgetting it sooner.</summary>
    public static readonly TimeSpan Remembered = TimeSpan.FromDays(7);

    // Seen again within an hour, a criterion keeps its time: every map of an island would otherwise write it again.
    private static readonly TimeSpan _renewal = TimeSpan.FromHours(1);

    private readonly ConcurrentDictionary<int, DateTimeOffset> _met = new();

    /// <summary>Raised with a criterion's id and when it was seen met, or <see langword="null"/> when it is forgotten; not when one is remembered (<see cref="Remember"/>).</summary>
    /// <remarks>Raised on the thread that saw it, a relay's read loop: a handler must not wait.</remarks>
    public event Action<int, DateTimeOffset?>? Changed;

    /// <summary>Gets the criteria met within <see cref="Remembered"/> of a moment.</summary>
    /// <param name="now">The moment.</param>
    /// <returns>Their ids.</returns>
    public IReadOnlySet<int> MetAt(DateTimeOffset now)
    {
        return _met.Where(pair => now - pair.Value < Remembered).Select(pair => pair.Key).ToFrozenSet();
    }

    /// <summary>Takes back a criterion seen met before, such as what the database kept, without raising an event.</summary>
    /// <param name="id">The criterion.</param>
    /// <param name="at">When it was seen met.</param>
    public void Remember(int id, DateTimeOffset at)
    {
        _met.AddOrUpdate(id, at, (_, known) => known > at ? known : at);
    }

    /// <summary>Records criteria a character was just seen past.</summary>
    /// <param name="ids">The criteria.</param>
    /// <param name="at">When.</param>
    public void Pass(IReadOnlyList<int> ids, DateTimeOffset at)
    {
        ArgumentNullException.ThrowIfNull(ids);

        foreach (var id in ids)
        {
            if (_met.TryGetValue(id, out var known) && at - known < _renewal)
                continue;

            _met[id] = at;
            Changed?.Invoke(id, at);
        }
    }

    /// <summary>Forgets criteria the server just refused a door for.</summary>
    /// <param name="ids">The criteria the door requires.</param>
    public void Forget(IReadOnlyList<int> ids)
    {
        ArgumentNullException.ThrowIfNull(ids);

        foreach (var id in ids)
        {
            if (_met.TryRemove(id, out _))
                Changed?.Invoke(id, null);
        }
    }
}
