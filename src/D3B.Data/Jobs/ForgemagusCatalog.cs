using MemoryPack;

namespace D3B.Data.Jobs;

/// <summary>Which smithmagic skill works on each item type (D621).</summary>
/// <remarks>
/// An entry of its own beside <see cref="JobCatalog"/>, so that a pack written before it still reads: it then has none, and
/// only what needs it says so. Sorted by item type and found by binary search; measured on client 3.7.14.18, no item type
/// has two skills. Loaded once and shared: nothing in it changes.
/// </remarks>
[MemoryPackable]
public sealed partial class ForgemagusCatalog
{
    /// <summary>The name of the pack entry holding the catalog.</summary>
    public const string EntryName = "jobs/forgemagus";

    /// <summary>Gets the item types and their skill, in ascending order of item type.</summary>
    public ReadOnlyMemory<ForgemagusType> Types { get; }

    /// <summary>Initializes a new instance of the <see cref="ForgemagusCatalog"/> class.</summary>
    /// <param name="types">The item types and their skill, in strictly ascending order of item type.</param>
    /// <exception cref="ArgumentException">The item types are not in strictly ascending order.</exception>
    [MemoryPackConstructor]
    public ForgemagusCatalog(ReadOnlyMemory<ForgemagusType> types)
    {
        Tables.CheckAscending(types.Span, static type => type.ItemTypeId, nameof(types));

        Types = types;
    }

    /// <summary>Finds the smithmagic skill that works on an item type.</summary>
    /// <param name="itemTypeId">The item type.</param>
    /// <param name="skillId">The skill, when found.</param>
    /// <returns>Whether a smithmagic skill works on it.</returns>
    public bool TryGetSkill(int itemTypeId, out int skillId)
    {
        var found = Tables.TryFind(Types.Span, itemTypeId, static type => type.ItemTypeId, out var type);

        skillId = found ? type.SkillId : 0;

        return found;
    }
}
