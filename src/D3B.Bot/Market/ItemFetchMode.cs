namespace D3B.Bot.Market;

/// <summary>What a price trip reads of each item it is given (D614).</summary>
public enum ItemFetchMode
{
    /// <summary>Its price, then its sales history unless one younger than 6 hours is known on the bot's server (D613).</summary>
    Prices,

    /// <summary>Its price and its sales history, however recent either is.</summary>
    PricesForced,

    /// <summary>Its sales history, however recent: the item is still followed to ask it, as the player's client does, and the price that comes with following it is recorded as usual.</summary>
    Histories,
}
