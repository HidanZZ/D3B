namespace D3B.Bot.Smithmagic;

/// <summary>How a restock's trip ended (D607).</summary>
/// <param name="End">Why it ends the run, or <see langword="null"/> when the run goes on, the rune lacking bought.</param>
/// <param name="Rune">The rune the end names, if any.</param>
/// <param name="Away">Whether it ended away from the workshop, the item in the bags.</param>
internal sealed record RestockResult(RestockEnd? End, int? Rune, bool Away);
