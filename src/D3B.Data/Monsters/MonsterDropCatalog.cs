using System.Collections.Frozen;
using MemoryPack;

namespace D3B.Data.Monsters;

/// <summary>What every monster may drop, found by monster and by item (D597).</summary>
/// <remarks>
/// An entry of its own beside <see cref="MonsterCatalog"/>, so that a pack written before it still reads: it then has none,
/// and only what needs it says so. Kept as flat arrays in the order of the monsters, then the client's; a drop's chances
/// by grade are a slice of one array. The drops are made once, when the entry is read, and shared: nothing in them changes.
/// </remarks>
[MemoryPackable]
public sealed partial class MonsterDropCatalog
{
    /// <summary>The name of the pack entry holding the catalog.</summary>
    public const string EntryName = "monsters/drops";

    private readonly FrozenDictionary<int, MonsterDrop[]> _byMonster;
    private readonly FrozenDictionary<int, MonsterDrop[]> _byItem;

    /// <summary>Gets every drop, by ascending monster.</summary>
    [MemoryPackIgnore]
    public IReadOnlyList<MonsterDrop> All { get; }

    [MemoryPackInclude]
    private int[] Monsters { get; }

    [MemoryPackInclude]
    private int[] Items { get; }

    // One more than the drops: drop i's chances run from Starts[i] to Starts[i + 1].
    [MemoryPackInclude]
    private int[] Starts { get; }

    [MemoryPackInclude]
    private double[] Percents { get; }

    [MemoryPackInclude]
    private int[] Thresholds { get; }

    [MemoryPackInclude]
    private int[] Caps { get; }

    [MemoryPackInclude]
    private bool[] Criteria { get; }

    /// <summary>Initializes a new instance of the <see cref="MonsterDropCatalog"/> class.</summary>
    /// <param name="drops">The drops, in any order.</param>
    public MonsterDropCatalog(IEnumerable<MonsterDrop> drops)
        : this(Flatten(drops))
    {
    }

    private MonsterDropCatalog((int[] Monsters, int[] Items, int[] Starts, double[] Percents, int[] Thresholds, int[] Caps, bool[] Criteria) flat)
        : this(flat.Monsters, flat.Items, flat.Starts, flat.Percents, flat.Thresholds, flat.Caps, flat.Criteria)
    {
    }

    [MemoryPackConstructor]
    private MonsterDropCatalog(int[] monsters, int[] items, int[] starts, double[] percents, int[] thresholds, int[] caps, bool[] criteria)
    {
        ArgumentNullException.ThrowIfNull(monsters);
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(starts);
        ArgumentNullException.ThrowIfNull(percents);
        ArgumentNullException.ThrowIfNull(thresholds);
        ArgumentNullException.ThrowIfNull(caps);
        ArgumentNullException.ThrowIfNull(criteria);

        var count = monsters.Length;

        if (items.Length != count || starts.Length != count + 1 || thresholds.Length != count || caps.Length != count || criteria.Length != count)
            throw new ArgumentException("The drops' arrays differ in length.", nameof(monsters));

        var all = new MonsterDrop[count];

        for (var i = 0; i < count; i++)
        {
            if (starts[i] > starts[i + 1] || starts[i + 1] > percents.Length)
                throw new ArgumentException($"The chances of monster {monsters[i]}'s drop of item {items[i]} are out of the array.", nameof(starts));

            all[i] = new MonsterDrop(monsters[i], items[i], percents[starts[i]..starts[i + 1]], thresholds[i], caps[i], criteria[i]);
        }

        Monsters = monsters;
        Items = items;
        Starts = starts;
        Percents = percents;
        Thresholds = thresholds;
        Caps = caps;
        Criteria = criteria;
        All = all;
        _byMonster = all.GroupBy(drop => drop.MonsterId).ToFrozenDictionary(group => group.Key, group => group.ToArray());
        _byItem = all.GroupBy(drop => drop.ItemId).ToFrozenDictionary(group => group.Key, group => group.ToArray());
    }

    /// <summary>Gets what a monster may drop.</summary>
    /// <param name="monsterId">The monster.</param>
    /// <returns>Its drops, in the client's order, none when it drops nothing.</returns>
    public IReadOnlyList<MonsterDrop> OfMonster(int monsterId)
    {
        return _byMonster.TryGetValue(monsterId, out var drops) ? drops : [];
    }

    /// <summary>Gets the monsters that may drop an item.</summary>
    /// <param name="itemId">The item.</param>
    /// <returns>The drops of it, by ascending monster, none when no monster drops it.</returns>
    public IReadOnlyList<MonsterDrop> OfItem(int itemId)
    {
        return _byItem.TryGetValue(itemId, out var drops) ? drops : [];
    }

    private static (int[] Monsters, int[] Items, int[] Starts, double[] Percents, int[] Thresholds, int[] Caps, bool[] Criteria) Flatten(IEnumerable<MonsterDrop> drops)
    {
        ArgumentNullException.ThrowIfNull(drops);

        // Stable: a monster's drops keep the order they were given in.
        var sorted = drops.OrderBy(drop => drop.MonsterId).ToArray();
        var starts = new int[sorted.Length + 1];
        var percents = new List<double>();

        for (var i = 0; i < sorted.Length; i++)
        {
            starts[i] = percents.Count;
            percents.AddRange(sorted[i].PercentByGrade);
        }

        starts[sorted.Length] = percents.Count;

        return (
            [.. sorted.Select(drop => drop.MonsterId)],
            [.. sorted.Select(drop => drop.ItemId)],
            starts,
            [.. percents],
            [.. sorted.Select(drop => drop.ProspectionThreshold)],
            [.. sorted.Select(drop => drop.MaxPerFight)],
            [.. sorted.Select(drop => drop.HasCriteria)]);
    }
}
