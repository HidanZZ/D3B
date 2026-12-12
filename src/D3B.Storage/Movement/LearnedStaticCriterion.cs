namespace D3B.Storage.Movement;

/// <summary>A server's static criterion (<c>Sc</c>) the host's characters were seen past, and when last (D677).</summary>
public sealed class LearnedStaticCriterion
{
    /// <summary>Gets the criterion's id, as the world graph's criteria name it.</summary>
    public int Id { get; init; }

    /// <summary>Gets or sets when a character was last seen past it.</summary>
    public DateTimeOffset MetAt { get; set; }
}
