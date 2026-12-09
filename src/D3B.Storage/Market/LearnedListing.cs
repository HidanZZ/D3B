namespace D3B.Storage.Market;

/// <summary>An equipment item's last objects on a server's marketplace, each with its lines, as a bot saw them listed (D630).</summary>
public sealed class LearnedListing
{
    /// <summary>Gets the game server, as the connection phase numbers it, 0 when its selection was not seen.</summary>
    public int ServerId { get; init; }

    /// <summary>Gets the item, as the client's tables number it.</summary>
    public int ItemId { get; init; }

    /// <summary>Gets or sets when the marketplace listed them.</summary>
    public DateTimeOffset SeenAt { get; set; }

    /// <summary>Gets or sets the objects, as <c>uid:price:effect=value,effect=value</c> joined by <c>;</c>, in the listing's order.</summary>
    public string Objects { get; set; } = "";
}
