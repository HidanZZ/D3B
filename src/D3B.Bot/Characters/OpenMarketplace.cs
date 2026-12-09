using System.Collections.Immutable;

namespace D3B.Bot.Characters;

/// <summary>The marketplace (« hôtel de vente ») the character has open, from the server's opening it to the exchange's end (D617).</summary>
/// <param name="IsBuying">Whether it opened to buy, its prices asked item by item; else to sell the character's own.</param>
/// <param name="LotSizes">The lots it sells by, smallest first, as its prices list them: 1, 10, 100 and 1000 in every marketplace.</param>
/// <param name="ItemTypes">The item types it sells, as the client's tables number them: the runes' marketplace sells runes, the resources' resources.</param>
public sealed record OpenMarketplace(bool IsBuying, ImmutableArray<int> LotSizes, ImmutableArray<int> ItemTypes)
{
    /// <summary>Tells whether it sells an item type.</summary>
    /// <param name="typeId">The type.</param>
    /// <returns>Whether it does.</returns>
    public bool Sells(int typeId)
    {
        return ItemTypes.Contains(typeId);
    }
}
