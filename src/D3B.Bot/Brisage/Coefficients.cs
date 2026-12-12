using System.Collections.Immutable;

namespace D3B.Bot.Brisage;

/// <summary>The items' coefficients of each server, with their history: every value a source gave, the latest by its source's date standing (D686).</summary>
/// <remarks>Servers are never mixed: a value is asked by server and item. A server's name is matched whatever its case.</remarks>
public sealed class Coefficients
{
    private readonly Lock _gate = new();
    private readonly Dictionary<(string Server, int ItemId), List<KeptCoefficient>> _history = new(new KeyComparer());
    private int _version;

    /// <summary>Gets a number that grows each time values are kept.</summary>
    public int Version => Volatile.Read(ref _version);

    /// <summary>Gets every value kept.</summary>
    public int Count
    {
        get
        {
            lock (_gate)
                return _history.Values.Sum(values => values.Count);
        }
    }

    /// <summary>Gets the servers values were kept for, in the order of their names, the one last imported first.</summary>
    public ImmutableArray<string> Servers
    {
        get
        {
            lock (_gate)
            {
                return [.. _history.Values.SelectMany(values => values).GroupBy(value => value.Server, StringComparer.OrdinalIgnoreCase)
                    .OrderByDescending(server => server.Max(value => value.ImportedAt)).ThenBy(server => server.Key, StringComparer.OrdinalIgnoreCase).Select(server => server.First().Server)];
            }
        }
    }

    /// <summary>Raised for each value kept, for the database to write it.</summary>
    public event Action<KeptCoefficient>? Recorded;

    /// <summary>Raised once an import kept values.</summary>
    public event EventHandler? Changed;

    /// <summary>Gets an item's coefficient on a server: the value of the latest source date, the latest import between two of one date.</summary>
    /// <param name="server">The server.</param>
    /// <param name="itemId">The item.</param>
    /// <returns>The value, or <see langword="null"/> when none was imported.</returns>
    public KeptCoefficient? Find(string server, int itemId)
    {
        lock (_gate)
            return _history.TryGetValue((server, itemId), out var values) ? values[^1] : null;
    }

    /// <summary>Gets every value of an item on a server, the oldest first.</summary>
    /// <param name="server">The server.</param>
    /// <param name="itemId">The item.</param>
    /// <returns>The values.</returns>
    public ImmutableArray<KeptCoefficient> HistoryOf(string server, int itemId)
    {
        lock (_gate)
            return _history.TryGetValue((server, itemId), out var values) ? [.. values] : [];
    }

    /// <summary>Keeps a value read back from the database, without raising anything.</summary>
    /// <param name="value">The value.</param>
    public void Remember(KeptCoefficient value)
    {
        ArgumentNullException.ThrowIfNull(value);

        lock (_gate)
            Keep(value);

        Interlocked.Increment(ref _version);
    }

    /// <summary>Keeps the values a part of a source's reading gives that D3B did not have.</summary>
    /// <remarks>A source is read a part at a time and each part kept as it comes, so that what came stays when the reading fails or stops.</remarks>
    /// <param name="reading">The part read.</param>
    /// <param name="sourceName">The source's name, kept beside each value.</param>
    /// <param name="now">The time of the import.</param>
    /// <returns>What was kept.</returns>
    public CoefficientImport Import(CoefficientReading reading, string sourceName, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(reading);
        ArgumentNullException.ThrowIfNull(sourceName);

        var added = new List<KeptCoefficient>();
        var known = 0;

        lock (_gate)
        {
            foreach (var observed in reading.Coefficients)
            {
                var value = new KeptCoefficient(observed.Server, observed.ItemId, observed.Value, observed.SourceDate, observed.Revision, now, sourceName);

                if (Keep(value))
                    added.Add(value);
                else
                    known++;
            }
        }

        foreach (var value in added)
            Recorded?.Invoke(value);

        if (added.Count > 0)
        {
            Interlocked.Increment(ref _version);
            Changed?.Invoke(this, EventArgs.Empty);
        }

        return new CoefficientImport(added.Count, known, [.. reading.Coefficients.Select(value => value.Server).Distinct(StringComparer.OrdinalIgnoreCase)], reading.Answers, reading.Skipped);
    }

    // A value of a date already kept for its server and item is the same one again: only a new date makes history.
    private bool Keep(KeptCoefficient value)
    {
        if (!_history.TryGetValue((value.Server, value.ItemId), out var values))
            _history[(value.Server, value.ItemId)] = values = [];

        if (values.Exists(kept => kept.SourceDate == value.SourceDate))
            return false;

        var at = values.FindLastIndex(kept => kept.SourceDate < value.SourceDate || (kept.SourceDate == value.SourceDate && kept.ImportedAt <= value.ImportedAt)) + 1;

        values.Insert(at, value);

        return true;
    }

    private sealed class KeyComparer : IEqualityComparer<(string Server, int ItemId)>
    {
        public bool Equals((string Server, int ItemId) x, (string Server, int ItemId) y)
        {
            return x.ItemId == y.ItemId && string.Equals(x.Server, y.Server, StringComparison.OrdinalIgnoreCase);
        }

        public int GetHashCode((string Server, int ItemId) obj)
        {
            return HashCode.Combine(StringComparer.OrdinalIgnoreCase.GetHashCode(obj.Server), obj.ItemId);
        }
    }
}
