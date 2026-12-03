namespace D3B.Storage.Smithmagic;

/// <summary>An exo run of an item, as the smithmagic activity recorded it (D618).</summary>
public sealed class KeptExoRun
{
    /// <summary>Gets the run's id.</summary>
    public Guid Id { get; init; }

    /// <summary>Gets the item, as the client's tables number it.</summary>
    public int ItemId { get; init; }

    /// <summary>Gets the exo's characteristic.</summary>
    public int Characteristic { get; init; }

    /// <summary>Gets or sets how many exo runes it passed.</summary>
    public int Attempts { get; set; }

    /// <summary>Gets or sets the kamas its runes cost at their marketplace prices.</summary>
    public long Kamas { get; set; }

    /// <summary>Gets or sets a value indicating whether its exo took.</summary>
    public bool Success { get; set; }

    /// <summary>Gets when its first rune was passed.</summary>
    public DateTimeOffset StartedAt { get; init; }

    /// <summary>Gets or sets when its last rune was passed.</summary>
    public DateTimeOffset EndedAt { get; set; }
}
