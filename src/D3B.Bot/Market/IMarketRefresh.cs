using D3B.Bot.Characters;

namespace D3B.Bot.Market;

/// <summary>Asks the marketplace a character has open for items' prices, one after the other, as a player would (D619).</summary>
public interface IMarketRefresh
{
    /// <summary>Raised with a character when its marketplace opens or closes, on the bot's thread.</summary>
    event EventHandler<CharacterKey>? CanRefreshChanged;

    /// <summary>Tells whether a character has a marketplace open to buy from, which <see cref="RefreshAsync"/> asks.</summary>
    /// <param name="character">The character.</param>
    /// <returns>Whether it can be asked now.</returns>
    bool CanRefresh(CharacterKey character);

    /// <summary>Asks the character's open marketplace for each item's price, one request at a time with the bot's delays, recording every answer.</summary>
    /// <param name="character">The character, whose marketplace is open (<see cref="CanRefresh"/>).</param>
    /// <param name="itemIds">The items, which the marketplace sells; the others get no answer and are skipped.</param>
    /// <param name="cancellationToken">Stops the refresh.</param>
    /// <returns>How many prices were recorded: fewer than the items when the marketplace closed on the way, which stops it.</returns>
    /// <exception cref="InvalidOperationException">The character has no marketplace open.</exception>
    Task<int> RefreshAsync(CharacterKey character, IEnumerable<int> itemIds, CancellationToken cancellationToken);
}
