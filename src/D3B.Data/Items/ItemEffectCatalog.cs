using MemoryPack;

namespace D3B.Data.Items;

/// <summary>The items' possible effects: what each piece of equipment rolls within, and each rune's bonus (D603).</summary>
/// <remarks>
/// <para>
/// The lists are sorted by item and found by binary search; an item's effects are a slice of one array (<see cref="Tables"/>).
/// Only the items whose <c>possibleEffects</c> the client fills are held; a weapon's are here too, as <see cref="WeaponCatalog"/>
/// holds them for its blows.
/// </para>
/// <para>Loaded once and shared: nothing in it changes.</para>
/// </remarks>
[MemoryPackable]
public sealed partial class ItemEffectCatalog
{
    /// <summary>The name of the pack entry holding the catalog.</summary>
    public const string EntryName = "items/effects";

    /// <summary>The effect by which an item's use grants an alteration, its <see cref="ItemEffect.DiceNum"/> the alteration's id.</summary>
    /// <remarks>
    /// Measured on client 3.7.14.18 (D632): 290 items hold it; the Minor Uchronic Elixir names 50, the alteration D501 measured,
    /// and the Nowel gifts' distribution 423, the alteration the owner's captured uses of it granted.
    /// </remarks>
    public const int AlterationEffectId = 2_892;

    /// <summary>Gets the items' lists, in ascending order of their item's identifier.</summary>
    public ReadOnlyMemory<ItemEffectList> Lists { get; }

    /// <summary>Gets the items' effects, each item's together, in the order of the lists.</summary>
    public ReadOnlyMemory<ItemEffect> Effects { get; }

    /// <summary>Initializes a new instance of the <see cref="ItemEffectCatalog"/> class.</summary>
    /// <param name="lists">The items' lists, in strictly ascending order of their item's identifier, each naming its own effects.</param>
    /// <param name="effects">The items' effects, each item's together and in the order of the lists.</param>
    /// <exception cref="ArgumentException">The lists are not in strictly ascending order, or a slice does not follow the one before.</exception>
    [MemoryPackConstructor]
    public ItemEffectCatalog(ReadOnlyMemory<ItemEffectList> lists, ReadOnlyMemory<ItemEffect> effects)
    {
        Tables.CheckAscending(lists.Span, static list => list.ItemId, nameof(lists));
        Tables.CheckSlices(lists.Span, static list => (list.FirstEffect, list.EffectCount), effects.Length, nameof(effects));

        Lists = lists;
        Effects = effects;
    }

    /// <summary>Gets an item's possible effects.</summary>
    /// <param name="itemId">The item's identifier.</param>
    /// <returns>Its effects, in the order the client lists them; none for an item the catalog lacks.</returns>
    public ReadOnlySpan<ItemEffect> EffectsOf(int itemId)
    {
        return Tables.TryFind(Lists.Span, itemId, static list => list.ItemId, out var list)
            ? Effects.Span.Slice(list.FirstEffect, list.EffectCount)
            : [];
    }

    /// <summary>Gets the alterations an item's use grants: its effects of <see cref="AlterationEffectId"/>, each naming one by its dice (D632).</summary>
    /// <param name="itemId">The item's identifier.</param>
    /// <returns>The alterations' ids, in the order the client lists them; none for an item whose use grants none.</returns>
    public IReadOnlyList<int> AlterationsOf(int itemId)
    {
        List<int>? alterations = null;

        foreach (var effect in EffectsOf(itemId))
        {
            if (effect.EffectId is AlterationEffectId)
                (alterations ??= []).Add(effect.DiceNum);
        }

        return alterations ?? [];
    }
}
