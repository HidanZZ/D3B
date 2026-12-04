namespace D3B.Bot.Smithmagic;

/// <summary>How fast a run passes its runes, as the owner's earlier tool offered it: x1, x2 or x3, or a pause of the player's own (D606, D623, D624).</summary>
/// <remarks>
/// A preset follows D3B's own pause between two steps (<see cref="Runtime.BotDelays.BetweenSteps"/>), the player's to raise in
/// the settings; no pace ever waits under <see cref="SmithmagicActivity.LeastAfterRune"/> after a rune.
/// </remarks>
public enum SmithmagicPace
{
    /// <summary>Three of D3B's pauses after a rune.</summary>
    X1 = 1,

    /// <summary>One of D3B's pauses after a rune.</summary>
    X2 = 2,

    /// <summary>Two fifths of D3B's pause after a rune.</summary>
    X3 = 3,

    /// <summary>The setup's own pause after a rune, in milliseconds (<see cref="SmithmagicSetup.CustomPause"/>).</summary>
    Custom = 4,
}
