namespace D3B.Bot.Smithmagic;

/// <summary>An exo or overmage run of an item: the exo or overmage runes it passed on one object, the kamas its runes cost, and whether the exo took or the overmage reached its target (D632, D653).</summary>
/// <remarks>Recorded as it goes, so that a run stopped, cut or ended by a crash counts its runes so far as failed.</remarks>
public sealed record ExoRun
{
    /// <summary>Gets the run's own id, which its record is written again under as it goes.</summary>
    public required Guid Id { get; init; }

    /// <summary>Gets the item, by its id in the client's table.</summary>
    public required int ItemId { get; init; }

    /// <summary>Gets the exo's characteristic, never one of the item's lines, or the overmaged line's, always one of them (D653).</summary>
    public required int Characteristic { get; init; }

    /// <summary>Gets how many exo runes it passed.</summary>
    public required int Attempts { get; init; }

    /// <summary>Gets the kamas its runes cost at their marketplace prices, the lines' runes between two exo runes included; a rune of no price known counts nothing.</summary>
    public required long Kamas { get; init; }

    /// <summary>Gets whether its last exo rune took.</summary>
    public required bool Success { get; init; }

    /// <summary>Gets when its first rune was passed.</summary>
    public required DateTimeOffset StartedAt { get; init; }

    /// <summary>Gets when its last rune was passed.</summary>
    public required DateTimeOffset EndedAt { get; init; }
}
