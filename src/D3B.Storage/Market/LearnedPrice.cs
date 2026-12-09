namespace D3B.Storage.Market;

/// <summary>An item's freshest price on a server's marketplaces, as a bot saw it (D617).</summary>
public sealed class LearnedPrice
{
    /// <summary>Gets the game server, as the connection phase numbers it, 0 when its selection was not seen.</summary>
    public int ServerId { get; init; }

    /// <summary>Gets the item, as the client's tables number it.</summary>
    public int ItemId { get; init; }

    /// <summary>Gets or sets the cheapest price of one, in kamas.</summary>
    public long UnitPrice { get; set; }

    /// <summary>Gets or sets the size of the lot that price comes from.</summary>
    public int LotSize { get; set; }

    /// <summary>Gets or sets when the marketplace listed it.</summary>
    public DateTimeOffset SeenAt { get; set; }

    /// <summary>Gets or sets the lots listed with that price, each size's cheapest, as <c>size:price</c> pairs joined by <c>;</c>, by ascending size; null when not kept (D622).</summary>
    public string? Lots { get; set; }
}
