namespace D3B.Storage.Market;

/// <summary>An item's last sales history on a server's marketplaces, as a bot read it (D600).</summary>
public sealed class LearnedHistory
{
    /// <summary>Gets the game server, as the connection phase numbers it, 0 when its selection was not seen.</summary>
    public int ServerId { get; init; }

    /// <summary>Gets the item, as the client's tables number it.</summary>
    public int ItemId { get; init; }

    /// <summary>Gets or sets when the marketplace gave it.</summary>
    public DateTimeOffset SeenAt { get; set; }

    /// <summary>Gets or sets the sales by hour, as <c>time:price:quantity</c> triples joined by <c>;</c>, the time in Unix milliseconds, the oldest first.</summary>
    public string Hours { get; set; } = "";

    /// <summary>Gets or sets the sales by day, written as <see cref="Hours"/>.</summary>
    public string Days { get; set; } = "";
}
