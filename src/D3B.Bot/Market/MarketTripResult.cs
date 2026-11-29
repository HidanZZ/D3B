namespace D3B.Bot.Market;

/// <summary>How a trip to the runes' marketplace ended (D595).</summary>
/// <param name="End">Why it ended before it was back where it started, or <see langword="null"/> once back.</param>
/// <param name="Away">Whether it ended away from where it started; from a workshop, the item in the bags.</param>
/// <param name="Recorded">How many prices it recorded, the purchases' listings aside.</param>
/// <param name="Asked">How many prices it meant to read.</param>
public sealed record MarketTripResult(MarketTripEnd? End, bool Away, int Recorded, int Asked);
