namespace D3B.Bot.Smithmagic;

/// <summary>A rune a run passed: the rune, its line, the line before and after, how it went, the magic pool left and what the rune cost (D620).</summary>
/// <param name="Rune">The rune's item.</param>
/// <param name="Characteristic">The line it was passed on.</param>
/// <param name="Before">The line's value before.</param>
/// <param name="After">The line's value after.</param>
/// <param name="Outcome">How it went.</param>
/// <param name="Pool">The magic pool after it, in hundredths of weight.</param>
/// <param name="Price">What one such rune costs on the marketplace, in kamas, if a price of it is known.</param>
/// <param name="At">When its result came.</param>
public sealed record SmithmagicStep(int Rune, int Characteristic, int Before, int After, ForgeOutcome Outcome, int Pool, long? Price, DateTimeOffset At);
