using MemoryPack;

namespace D3B.Data.Items;

/// <summary>The items' sets and the items each holds, which an item's card names under its level (D643).</summary>
/// <remarks>
/// Its own entry, apart from <see cref="ItemCatalog"/>, so that a pack written before it still reads: the host then names no
/// set. Each table is sorted by its key and found by binary search.
/// </remarks>
[MemoryPackable]
public sealed partial class ItemSetCatalog
{
    /// <summary>The name of the pack entry holding the catalog.</summary>
    public const string EntryName = "items/sets";

    /// <summary>Gets the sets, in ascending order of identifier.</summary>
    public ReadOnlyMemory<ItemSet> Sets { get; }

    /// <summary>Gets the items of a set, in ascending order of item.</summary>
    public ReadOnlyMemory<ItemSetMember> Members { get; }

    /// <summary>Initializes a new instance of the <see cref="ItemSetCatalog"/> class.</summary>
    /// <param name="sets">The sets, in strictly ascending order of identifier.</param>
    /// <param name="members">The items of a set, in strictly ascending order of item.</param>
    /// <exception cref="ArgumentException">A table is not in strictly ascending order.</exception>
    [MemoryPackConstructor]
    public ItemSetCatalog(ReadOnlyMemory<ItemSet> sets, ReadOnlyMemory<ItemSetMember> members)
    {
        Tables.CheckAscending(sets.Span, static set => set.Id, nameof(sets));
        Tables.CheckAscending(members.Span, static member => member.ItemId, nameof(members));

        Sets = sets;
        Members = members;
    }

    /// <summary>Finds the set of an item.</summary>
    /// <param name="itemId">The item.</param>
    /// <param name="set">Its set, when it has one.</param>
    /// <returns>Whether the item is of a set.</returns>
    public bool TryGetSetOf(int itemId, out ItemSet set)
    {
        set = default;

        return Tables.TryFind(Members.Span, itemId, static member => member.ItemId, out var member)
            && Tables.TryFind(Sets.Span, member.SetId, static found => found.Id, out set);
    }
}
