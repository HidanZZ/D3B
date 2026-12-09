namespace D3B.Bot.Market;

/// <summary>How a purchase on the marketplace ended (D619).</summary>
public enum PurchaseOutcome
{
    /// <summary>The server sold the lot, and said so.</summary>
    Bought,

    /// <summary>The character has no marketplace open to buy from: nothing was sent.</summary>
    NotOpen,

    /// <summary>The marketplace did not list the item in time, nor answer the purchase.</summary>
    NoAnswer,

    /// <summary>Nobody sells the item by that lot, or the marketplace sells by no such lot: nothing was bought.</summary>
    NoOffer,

    /// <summary>The cheapest lot costs more than the price of one allowed: nothing was bought.</summary>
    TooExpensive,

    /// <summary>The cheapest lot costs more than the kamas the caller may still spend: nothing was bought.</summary>
    OverBudget,

    /// <summary>The character carries fewer kamas than the lot costs: nothing was bought.</summary>
    NotEnoughKamas,

    /// <summary>The character could not carry the lot: nothing was bought.</summary>
    PodsFull,

    /// <summary>The server refused the purchase.</summary>
    Refused,

    /// <summary>The marketplace closed before the purchase was answered.</summary>
    Closed,
}
