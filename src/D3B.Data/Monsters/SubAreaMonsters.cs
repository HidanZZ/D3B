using System.Collections.Frozen;
using MemoryPack;

namespace D3B.Data.Monsters;

/// <summary>Which monsters live in each sub-area, and where each monster lives (D622).</summary>
/// <remarks>
/// The sub-areas' own lists, those <see cref="World.WorldAtlas.Monsters"/> keeps and a hunt reads, found both ways: the monsters
/// of events and quests that only their own <c>subareas</c> name stay out. An entry of its own, so that a pack written before
/// it still reads: it then has none, and only what needs it says so. Kept as flat arrays sorted by sub-area, a sub-area's
/// monsters a slice of one array, ascending.
/// </remarks>
[MemoryPackable]
public sealed partial class SubAreaMonsters
{
    /// <summary>The name of the pack entry holding the table.</summary>
    public const string EntryName = "monsters/subareas";

    private readonly FrozenDictionary<int, int[]> _monsters;
    private readonly FrozenDictionary<int, int[]> _subAreas;

    [MemoryPackInclude]
    private int[] SubAreaIds { get; }

    // One more than the sub-areas: sub-area i's monsters run from Starts[i] to Starts[i + 1].
    [MemoryPackInclude]
    private int[] Starts { get; }

    [MemoryPackInclude]
    private int[] MonsterIds { get; }

    /// <summary>Initializes a new instance of the <see cref="SubAreaMonsters"/> class.</summary>
    /// <param name="monstersBySubArea">The monsters of each sub-area.</param>
    public SubAreaMonsters(IReadOnlyDictionary<int, IReadOnlyList<int>> monstersBySubArea)
        : this(Flatten(monstersBySubArea))
    {
    }

    private SubAreaMonsters((int[] SubAreaIds, int[] Starts, int[] MonsterIds) flat)
        : this(flat.SubAreaIds, flat.Starts, flat.MonsterIds)
    {
    }

    [MemoryPackConstructor]
    private SubAreaMonsters(int[] subAreaIds, int[] starts, int[] monsterIds)
    {
        ArgumentNullException.ThrowIfNull(subAreaIds);
        ArgumentNullException.ThrowIfNull(starts);
        ArgumentNullException.ThrowIfNull(monsterIds);

        if (starts.Length != subAreaIds.Length + 1)
            throw new ArgumentException("The sub-areas' arrays differ in length.", nameof(starts));

        Tables.CheckAscending<int>(subAreaIds, static id => id, "sub-areas");

        var monsters = new Dictionary<int, int[]>();

        for (var i = 0; i < subAreaIds.Length; i++)
        {
            if (starts[i] > starts[i + 1] || starts[i + 1] > monsterIds.Length)
                throw new ArgumentException($"The monsters of sub-area {subAreaIds[i]} are out of the array.", nameof(starts));

            monsters[subAreaIds[i]] = monsterIds[starts[i]..starts[i + 1]];
        }

        SubAreaIds = subAreaIds;
        Starts = starts;
        MonsterIds = monsterIds;
        _monsters = monsters.ToFrozenDictionary();
        _subAreas = monsters
            .SelectMany(pair => pair.Value.Select(monster => (Monster: monster, SubArea: pair.Key)))
            .GroupBy(pair => pair.Monster)
            .ToFrozenDictionary(group => group.Key, group => group.Select(pair => pair.SubArea).Distinct().Order().ToArray());
    }

    /// <summary>Gets the monsters that live in a sub-area.</summary>
    /// <param name="subAreaId">The sub-area.</param>
    /// <returns>Its monsters, ascending, none for a sub-area of no monster.</returns>
    public IReadOnlyList<int> MonstersOf(int subAreaId)
    {
        return _monsters.TryGetValue(subAreaId, out var monsters) ? monsters : [];
    }

    /// <summary>Gets the sub-areas a monster lives in.</summary>
    /// <param name="monsterId">The monster.</param>
    /// <returns>Its sub-areas, ascending, none for a monster that lives nowhere.</returns>
    public IReadOnlyList<int> SubAreasOf(int monsterId)
    {
        return _subAreas.TryGetValue(monsterId, out var subAreas) ? subAreas : [];
    }

    private static (int[] SubAreaIds, int[] Starts, int[] MonsterIds) Flatten(IReadOnlyDictionary<int, IReadOnlyList<int>> monstersBySubArea)
    {
        ArgumentNullException.ThrowIfNull(monstersBySubArea);

        var subAreas = monstersBySubArea.Keys.Order().ToArray();
        var starts = new int[subAreas.Length + 1];
        var monsters = new List<int>();

        for (var i = 0; i < subAreas.Length; i++)
        {
            starts[i] = monsters.Count;
            monsters.AddRange(monstersBySubArea[subAreas[i]].Distinct().Order());
        }

        starts[subAreas.Length] = monsters.Count;

        return (subAreas, starts, [.. monsters]);
    }
}
