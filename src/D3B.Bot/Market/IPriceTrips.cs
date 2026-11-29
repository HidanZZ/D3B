using D3B.Bot.Characters;

namespace D3B.Bot.Market;

/// <summary>Sends a character to the nearest runes' marketplace to read a list of prices, then back where it started (D595).</summary>
public interface IPriceTrips
{
    /// <summary>Tells why a character cannot go now, if it cannot.</summary>
    /// <param name="character">The character.</param>
    /// <returns>Why not, or <see langword="null"/> when it may go.</returns>
    PriceTripBlock? BlockOf(CharacterKey character);

    /// <summary>Gets where a character's price trip stands, while one goes on.</summary>
    /// <param name="character">The character.</param>
    /// <returns>The trip's step, or <see langword="null"/> when none goes on.</returns>
    MarketTripStep? StepOf(CharacterKey character);

    /// <summary>Goes to the nearest runes' marketplace, the zaaps allowed as the bank's journey allows them, reads each item's price one request at a time with the bot's delays, and comes back.</summary>
    /// <param name="character">The character.</param>
    /// <param name="itemIds">The items, which the marketplace sells; the others get no answer and are skipped.</param>
    /// <param name="cancellationToken">Stops the trip where it stands.</param>
    /// <returns>How it ended: back where it started with what it recorded, or why not.</returns>
    Task<MarketTripResult> RunAsync(CharacterKey character, IEnumerable<int> itemIds, CancellationToken cancellationToken);
}
