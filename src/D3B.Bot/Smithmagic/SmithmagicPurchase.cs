namespace D3B.Bot.Smithmagic;

/// <summary>A lot of runes a run bought on the marketplace (D619).</summary>
/// <param name="Rune">The rune.</param>
/// <param name="Quantity">How many came.</param>
/// <param name="Paid">The kamas it cost.</param>
/// <param name="At">When the server sold it.</param>
public sealed record SmithmagicPurchase(int Rune, int Quantity, long Paid, DateTimeOffset At);
