namespace D3B.Bot.Smithmagic;

/// <summary>What a rune did, as the players name it (D615).</summary>
public enum ForgeOutcome
{
    /// <summary>Critical success: the rune landed and nothing else moved.</summary>
    SC,

    /// <summary>Neutral success: the rune landed, paid for by another line or by the magic pool.</summary>
    SN,

    /// <summary>Failure: the rune's effect did not land.</summary>
    EC,
}
