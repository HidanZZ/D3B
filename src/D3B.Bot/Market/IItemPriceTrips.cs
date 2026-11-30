using D3B.Bot.Characters;

namespace D3B.Bot.Market;

/// <summary>Sends a character to read the prices or sales histories of any items, through every kind of marketplace they need, in one trip and back (D597, D599, D601).</summary>
public interface IItemPriceTrips
{
    /// <summary>Tells whether a character can go now.</summary>
    /// <param name="character">The character.</param>
    /// <param name="whyNot">Why not, in the app's words, when it cannot.</param>
    /// <returns>Whether it may go.</returns>
    bool CanFetch(CharacterKey character, out string? whyNot);

    /// <summary>Goes to the nearest marketplace of each kind that sells the items, nearest first, reads what the mode asks of each item one request at a time with the bot's delays, and comes back once; a marketplace that fails is skipped, the trip going on to the next.</summary>
    /// <param name="character">The character.</param>
    /// <param name="itemIds">The items.</param>
    /// <param name="mode">What is read of each item.</param>
    /// <param name="cancellationToken">Stops the trip where it stands.</param>
    /// <returns>How many items had their prices and their histories read, the marketplaces skipped and why, and the items no marketplace D3B knows sells, left out before leaving.</returns>
    /// <exception cref="InvalidOperationException">The character cannot go, no marketplace D3B knows sells any of the items, or the trip ended before it was back: the message says why.</exception>
    Task<ItemPriceFetch> FetchAsync(CharacterKey character, IReadOnlyCollection<int> itemIds, ItemFetchMode mode, CancellationToken cancellationToken);
}
