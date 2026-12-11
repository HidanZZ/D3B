namespace D3B.Storage.Fights;

/// <summary>A character's fight and what it brought, as its bot recorded it at the fight's end (D624).</summary>
public sealed class KeptLoot
{
    /// <summary>Gets the row's own key.</summary>
    public long Id { get; init; }

    /// <summary>Gets the account of the character that fought.</summary>
    public long AccountId { get; init; }

    /// <summary>Gets the character that fought.</summary>
    public long CharacterId { get; init; }

    /// <summary>Gets when the fight ended.</summary>
    public DateTimeOffset At { get; init; }

    /// <summary>Gets the map it was fought on.</summary>
    public int MapId { get; init; }

    /// <summary>Gets the enemy team's monsters, one a monster, joined by <c>,</c>.</summary>
    public required string Monsters { get; init; }

    /// <summary>Gets the items won, as <c>item:quantity</c> pairs joined by <c>;</c>.</summary>
    public required string Items { get; init; }

    /// <summary>Gets how long the fight lasted, in milliseconds.</summary>
    public long DurationMs { get; init; }

    /// <summary>Gets the prospecting recorded with it.</summary>
    public int Prospection { get; init; }
}
