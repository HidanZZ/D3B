using System.Runtime.InteropServices;

namespace D3B.Data.Items;

/// <summary>Where an item's possible effects are in <see cref="ItemEffectCatalog.Effects"/>: a slice of it.</summary>
/// <remarks>Unmanaged and packed, as <see cref="Item"/>.</remarks>
[StructLayout(LayoutKind.Sequential, Pack = 1)]
public readonly struct ItemEffectList
{
    /// <summary>Gets the item, in <see cref="ItemCatalog"/>.</summary>
    public int ItemId { get; init; }

    /// <summary>Gets the index of its first effect in <see cref="ItemEffectCatalog.Effects"/>.</summary>
    public int FirstEffect { get; init; }

    /// <summary>Gets how many effects it has.</summary>
    public byte EffectCount { get; init; }
}
