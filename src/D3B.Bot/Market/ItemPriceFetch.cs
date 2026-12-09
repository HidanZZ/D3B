using System.Globalization;

namespace D3B.Bot.Market;

/// <summary>How a trip for items' prices went, back where it started: the prices and sales histories read, and what it left out (D622, D624, D626).</summary>
/// <param name="Recorded">How many items had their prices read.</param>
/// <param name="Histories">How many items had their sales histories read.</param>
/// <param name="Skipped">The marketplaces it skipped on the way, and why.</param>
/// <param name="Unsold">The items it left out before leaving: the pack lacks them, or no marketplace D3B saw open lists their type.</param>
public sealed record ItemPriceFetch(int Recorded, int Histories, IReadOnlyList<MarketStopSkip> Skipped, IReadOnlyList<int> Unsold)
{
    /// <summary>Gets what the app says of what was left out, in its language: a line a marketplace skipped, then one for the items no marketplace sells.</summary>
    public IReadOnlyList<string> Notes => [.. Skipped.Select(skip => skip.Text), .. Unsold.Count > 0 ? [string.Format(CultureInfo.CurrentCulture, MarketTexts.Text("Unsold").ToString(), Unsold.Count)] : Array.Empty<string>()];
}
