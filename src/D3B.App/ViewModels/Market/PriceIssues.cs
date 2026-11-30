using D3B.App.Localization;

namespace D3B.App.ViewModels.Market;

/// <summary>Says how many prices a page lacks and how many are old (D598).</summary>
internal static class PriceIssues
{
    /// <summary>Says the prices missing and old, each only when some are.</summary>
    /// <param name="localizer">The app's texts.</param>
    /// <param name="missing">How many items have no price.</param>
    /// <param name="old">How many have one older than <see cref="PriceBook.StaleAfter"/>.</param>
    /// <returns>The text, empty when none is missing or old.</returns>
    public static string Say(Localizer localizer, int missing, int old)
    {
        var parts = new List<string>();

        if (missing > 0)
            parts.Add(localizer.Plural("ProfitPricesMissing", missing));

        if (old > 0)
            parts.Add(localizer.Plural("ProfitPricesOld", old));

        return string.Join(" · ", parts);
    }
}
