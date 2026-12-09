using System.Runtime.InteropServices;

namespace D3B.Data.Items;

/// <summary>An item of a set: the item and its set, as the client's item names it in <c>itemSetId</c> (D641).</summary>
/// <remarks>Unmanaged and packed, as <see cref="Item"/>.</remarks>
[StructLayout(LayoutKind.Sequential, Pack = 1)]
public readonly struct ItemSetMember
{
    /// <summary>Gets the item.</summary>
    public int ItemId { get; }

    /// <summary>Gets its set.</summary>
    public int SetId { get; }

    /// <summary>Initializes a new instance of the <see cref="ItemSetMember"/> struct.</summary>
    /// <param name="itemId">The item.</param>
    /// <param name="setId">Its set.</param>
    public ItemSetMember(int itemId, int setId)
    {
        ItemId = itemId;
        SetId = setId;
    }
}
