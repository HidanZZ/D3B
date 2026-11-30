using D3B.Bot.Characters;

namespace D3B.Bot.Market;

/// <summary>Sends a character to read the prices of any items, through every kind of marketplace they need, in one trip and back (D597).</summary>
public interface IItemPriceTrips
{
    /// <summary>Tells whether a character can go now.</summary>
    /// <param name="character">The character.</param>
    /// <param name="whyNot">Why not, in the app's words, when it cannot.</param>
    /// <returns>Whether it may go.</returns>
    bool CanFetch(CharacterKey character, out string? whyNot);

    /// <summary>Goes to the nearest marketplace of each kind that sells the items, nearest first, reads each item's prices one request at a time with the bot's delays, and comes back once.</summary>
    /// <param name="character">The character.</param>
    /// <param name="itemIds">The items.</param>
    /// <param name="cancellationToken">Stops the trip where it stands.</param>
    /// <returns>How many items had their prices read.</returns>
    /// <exception cref="InvalidOperationException">The character cannot go, or the trip ended before it was back: the message says why.</exception>
    Task<int> FetchAsync(CharacterKey character, IReadOnlyCollection<int> itemIds, CancellationToken cancellationToken);
}
