using System.Collections.Immutable;

namespace D3B.Bot.Characters;

/// <summary>The marketplace (« hôtel de vente ») the character has open, from the server's opening it to the exchange's end (D619).</summary>
/// <param name="IsBuying">Whether it opened to buy, its prices asked item by item; else to sell the character's own.</param>
/// <param name="LotSizes">The lots it sells by, smallest first, as its prices list them: 1, 10, 100 and 1000 in every marketplace.</param>
/// <param name="ItemTypes">The item types it sells, as the client's tables number them: the runes' marketplace sells runes, the resources' resources.</param>
public sealed record OpenMarketplace(bool IsBuying, ImmutableArray<int> LotSizes, ImmutableArray<int> ItemTypes)
{
    /// <summary>Gets the character's lots on sale in it, when it opened to sell: as it opened, then each lot put on sale, repriced or gone (D687).</summary>
    public ImmutableArray<SellerLot> Lots { get; init; } = [];

    /// <summary>Gets the tax on a lot put on sale, in percent of its price: 2 on 3.8.4.8 (D687).</summary>
    public double TaxPercent { get; init; }

    /// <summary>Gets the tax on a lot's price changed, in percent of its new price: 2 on 3.8.4.8 (D687).</summary>
    public double ChangeTaxPercent { get; init; }

    /// <summary>Gets the most lots one account may have on sale in it, as its description says: 432 on 3.8.4.8, guessed (D687); 0 when not said.</summary>
    public int MostLots { get; init; }

    /// <summary>Tells whether it sells an item type.</summary>
    /// <param name="typeId">The type.</param>
    /// <returns>Whether it does.</returns>
    public bool Sells(int typeId)
    {
        return ItemTypes.Contains(typeId);
    }
}
