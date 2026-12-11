namespace D3B.Storage.Smithmagic;

/// <summary>What the smithmagic runs did to one object, by its uid, as <see cref="D3B.Bot.Smithmagic.SmithmagicItems"/> knows it (D641).</summary>
public sealed class KeptSmithmagicItem
{
    /// <summary>Gets the object's uid.</summary>
    public int Uid { get; init; }

    /// <summary>Gets the item, as the client's tables number it.</summary>
    public int ItemId { get; init; }

    /// <summary>Gets or sets each rune passed, as <c>rune:count:kamas</c>, separated by <c>;</c>.</summary>
    public string Runes { get; set; } = "";

    /// <summary>Gets or sets the runes passed that the critical success took.</summary>
    public int Criticals { get; set; }

    /// <summary>Gets or sets the runes passed that the neutral success took.</summary>
    public int Neutrals { get; set; }

    /// <summary>Gets or sets the runes passed that failed.</summary>
    public int Failures { get; set; }

    /// <summary>Gets or sets the kamas of the runes passed.</summary>
    public long KamasSpent { get; set; }

    /// <summary>Gets or sets the runes passed of no price known.</summary>
    public int Unpriced { get; set; }

    /// <summary>Gets or sets the exo runes passed.</summary>
    public int ExoAttempts { get; set; }

    /// <summary>Gets or sets the kamas of the object's exo runs.</summary>
    public long ExoKamas { get; set; }

    /// <summary>Gets or sets the exo run the object is in, if any.</summary>
    public Guid? ExoRunId { get; set; }

    /// <summary>Gets or sets the time spent forging it.</summary>
    public TimeSpan Duration { get; set; }

    /// <summary>Gets or sets when its first rune was passed.</summary>
    public DateTimeOffset FirstAt { get; set; }

    /// <summary>Gets or sets when its last rune was passed.</summary>
    public DateTimeOffset LastAt { get; set; }
}
