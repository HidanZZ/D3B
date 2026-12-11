namespace D3B.Bot.Market;

/// <summary>An item's sales on a marketplace over an hour or a day, as its history gives them (D627).</summary>
/// <param name="Time">When the period's last sale was, in UTC: the server gives no period's start.</param>
/// <param name="AveragePrice">The average price of one, in kamas.</param>
/// <param name="Quantity">How many were sold, in items, not lots.</param>
public readonly record struct MarketSale(DateTimeOffset Time, long AveragePrice, int Quantity);
