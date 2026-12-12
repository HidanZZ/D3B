namespace D3B.Storage.Brisage;

/// <summary>An item's coefficient on a server as a source gave it, one row a value, so that its history is kept (D686).</summary>
public sealed class ImportedCoefficient
{
    /// <summary>Gets the row's id.</summary>
    public int Id { get; init; }

    /// <summary>Gets the game server, by its name.</summary>
    public string Server { get; init; } = "";

    /// <summary>Gets the item.</summary>
    public int ItemId { get; init; }

    /// <summary>Gets the coefficient, in percent.</summary>
    public double Value { get; init; }

    /// <summary>Gets when the source dated the value.</summary>
    public DateTimeOffset SourceDate { get; init; }

    /// <summary>Gets the source's revision of the value, if it gave one.</summary>
    public int? Revision { get; init; }

    /// <summary>Gets when D3B imported it.</summary>
    public DateTimeOffset ImportedAt { get; init; }

    /// <summary>Gets the source's name.</summary>
    public string Source { get; init; } = "";
}
