using System.Globalization;

namespace D3B.Bot.Market;

/// <summary>A marketplace a trip of several stops skipped, and why: its items' prices were not read (D624).</summary>
/// <param name="Kind">The kind of marketplace.</param>
/// <param name="End">Why it was skipped.</param>
/// <param name="Items">How many items' prices were to be read there.</param>
public sealed record MarketStopSkip(MarketplaceKind Kind, MarketStopEnd End, int Items)
{
    /// <summary>Gets what the app says of it, in its language.</summary>
    public string Text => string.Format(CultureInfo.CurrentCulture, MarketTexts.Text($"Skipped{End}").ToString(), MarketTexts.Text($"Kind{Kind}").ToString(), Items);
}
