using System.Runtime.InteropServices;

namespace D3B.Data.Items;

/// <summary>A set of items, such as « Panoplie des Sous-bois », from the client's <c>ItemSetsDataRoot</c> (D629).</summary>
/// <remarks>Unmanaged and packed, as <see cref="Item"/>.</remarks>
[StructLayout(LayoutKind.Sequential, Pack = 1)]
public readonly struct ItemSet
{
    /// <summary>Gets the set's identifier.</summary>
    public int Id { get; }

    /// <summary>Gets the text naming it, by identifier.</summary>
    public int NameId { get; }

    /// <summary>Initializes a new instance of the <see cref="ItemSet"/> struct.</summary>
    /// <param name="id">Its identifier.</param>
    /// <param name="nameId">The text naming it.</param>
    public ItemSet(int id, int nameId)
    {
        Id = id;
        NameId = nameId;
    }
}
