namespace D3B.Bot.Smithmagic;

/// <summary>How fast a run passes its runes, as the owner's earlier tool offered it: x1, x2 or x3 (D606).</summary>
/// <remarks>
/// The fastest is D3B's own pause between two steps (<see cref="Runtime.BotDelays.BetweenSteps"/>), measured as the least the
/// client follows and the player's to raise: a slower pace waits that pause again once or twice more after each rune, so that
/// no pace ever goes below it.
/// </remarks>
public enum SmithmagicPace
{
    /// <summary>Three pauses between two runes.</summary>
    X1 = 1,

    /// <summary>Two pauses between two runes.</summary>
    X2 = 2,

    /// <summary>One pause between two runes, D3B's least.</summary>
    X3 = 3,
}
