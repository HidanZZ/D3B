using System.Collections.Immutable;

namespace D3B.Bot.Settings;

/// <summary>An item a seller keeps on sale, as its profile says (D687).</summary>
/// <param name="ItemId">The item.</param>
/// <param name="Floor">The least one of the item is ever put on sale or repriced at, in kamas: a lot's price is never under it times its size.</param>
/// <param name="Lots">The lots it is sold by.</param>
/// <param name="ListsStock">Whether new lots are put on sale from the stacks the marketplace offers, the bags' and, as the client lists them, the bank's.</param>
/// <param name="MostLots">The most lots of the item on sale at once, every lot counted; the marketplace's own limit applies too.</param>
public sealed record ItemSale(int ItemId, long Floor, ItemSaleLots Lots, bool ListsStock, int MostLots)
{
    /// <summary>The most lots of one item a profile may keep on sale.</summary>
    public const int MostLotsLimit = 100;

    /// <summary>The lots of an item a new line of the profile keeps on sale.</summary>
    public const int DefaultMostLots = 5;

    /// <summary>Gets the sizes of the lots it is sold by, smallest first.</summary>
    public ImmutableArray<int> Sizes => [.. SizesOf(Lots)];

    /// <summary>Gets the sizes some lots name, smallest first.</summary>
    /// <param name="lots">The lots.</param>
    /// <returns>1, 10 and 100, those named.</returns>
    public static IEnumerable<int> SizesOf(ItemSaleLots lots)
    {
        if (lots.HasFlag(ItemSaleLots.One))
            yield return 1;

        if (lots.HasFlag(ItemSaleLots.Ten))
            yield return 10;

        if (lots.HasFlag(ItemSaleLots.Hundred))
            yield return 100;
    }

    /// <summary>Gets the lot of a size.</summary>
    /// <param name="size">1, 10 or 100.</param>
    /// <returns>The lot; <see cref="ItemSaleLots.None"/> for any other size.</returns>
    public static ItemSaleLots LotOf(int size)
    {
        return size switch
        {
            1 => ItemSaleLots.One,
            10 => ItemSaleLots.Ten,
            100 => ItemSaleLots.Hundred,
            _ => ItemSaleLots.None,
        };
    }
}
