using System.Runtime.InteropServices;

namespace D3B.Data.Items;

/// <summary>One of an item's possible effects, from the client's <c>possibleEffects</c>: a characteristic it gives, rolled within its dice, or a rune's bonus.</summary>
/// <remarks>
/// The effect is an effect of <see cref="Effects.EffectCatalog"/>, which names the characteristic it changes and its power
/// rate, what a smithmagic rune weighs by (D617). A line rolled within a range writes its least as <see cref="DiceNum"/> and its
/// most as <see cref="DiceSide"/>; a single value is <see cref="DiceNum"/> with <see cref="DiceSide"/> 0. Unmanaged and packed,
/// as <see cref="Item"/>.
/// </remarks>
[StructLayout(LayoutKind.Sequential, Pack = 1)]
public readonly struct ItemEffect
{
    /// <summary>Gets the effect, in <see cref="Effects.EffectCatalog"/>.</summary>
    public int EffectId { get; init; }

    /// <summary>Gets the client's <c>diceNum</c>: the least roll, or the value.</summary>
    public int DiceNum { get; init; }

    /// <summary>Gets the client's <c>diceSide</c>: the most roll, or 0 when the effect has one value.</summary>
    public int DiceSide { get; init; }

    /// <summary>Gets the client's <c>value</c>.</summary>
    public int Value { get; init; }

    /// <summary>Gets the least value the effect rolls.</summary>
    public int Least => DiceSide is 0 ? DiceNum : Math.Min(DiceNum, DiceSide);

    /// <summary>Gets the most value the effect rolls.</summary>
    public int Most => DiceSide is 0 ? DiceNum : Math.Max(DiceNum, DiceSide);
}
