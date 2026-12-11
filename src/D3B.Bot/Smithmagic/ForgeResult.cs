namespace D3B.Bot.Smithmagic;

/// <summary>The server's result of a rune applied (D617).</summary>
/// <param name="Outcome">1 when the rune's effect did not land, 2 when it did.</param>
/// <param name="Target">The item as it now is, and its magic pool.</param>
/// <param name="ReliquatTransition">How the pool changed: 0 kept, 1 gained, 2 lost.</param>
public sealed record ForgeResult(int Outcome, ForgeTarget Target, int ReliquatTransition);
