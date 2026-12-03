namespace D3B.Bot.Market;

/// <summary>The lots the marketplaces last listed of each item, each size's cheapest, of the server <see cref="IItemPrices"/> gives (D610).</summary>
public interface IItemLotPrices
{
    /// <summary>Gets the lots last listed of an item.</summary>
    /// <param name="itemId">The item.</param>
    /// <returns>Its lots by ascending size, only the sizes offered; <see langword="null"/> when no bot ever listed it.</returns>
    IReadOnlyList<LotPrice>? LotsOf(int itemId);

    /// <summary>Gets when an item's lots were last listed.</summary>
    /// <param name="itemId">The item.</param>
    /// <returns>When, or <see langword="null"/> when no bot ever listed it.</returns>
    DateTimeOffset? SeenAt(int itemId);
}
