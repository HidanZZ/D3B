namespace D3B.Storage.Selling;

/// <summary>A lot of a character's the seller saw sold, kept for a later report (D687).</summary>
public sealed class KeptSale
{
    /// <summary>Gets the row's own key.</summary>
    public long Id { get; init; }

    /// <summary>Gets the account of the character that sold.</summary>
    public long AccountId { get; init; }

    /// <summary>Gets the character that sold.</summary>
    public long CharacterId { get; init; }

    /// <summary>Gets the game server the character plays on; 0 when not known.</summary>
    public int ServerId { get; init; }

    /// <summary>Gets the item sold.</summary>
    public int ItemId { get; init; }

    /// <summary>Gets the lot's size.</summary>
    public int Quantity { get; init; }

    /// <summary>Gets the lot's price, before the marketplace's tax.</summary>
    public long Price { get; init; }

    /// <summary>Gets when it was seen sold.</summary>
    public DateTimeOffset SoldAt { get; init; }
}
