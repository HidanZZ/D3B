using D3B.App.Localization;
using D3B.App.ViewModels.Market;
using D3B.Bot.Smithmagic;

namespace D3B.App.ViewModels.Crafting;

/// <summary>Prices an exo or an overmage of an item as the craft page's exos tab and the smithmagic workspace show it, and says its figures (D630).</summary>
internal static class ExoProfit
{
    /// <summary>Prices an exo or an overmage of an item.</summary>
    /// <param name="itemId">The item.</param>
    /// <param name="listing">The item's listing, read, or <see langword="null"/> when none was seen.</param>
    /// <param name="stat">The exo or overmage.</param>
    /// <param name="ranges">The item's natural lines.</param>
    /// <param name="catalog">The ordinary runes.</param>
    /// <param name="priceOf">Gives a rune's price of one.</param>
    /// <param name="defaults">The chance and roll the page reckons with.</param>
    /// <param name="setup">The item's saved setup, whose own chance and roll stand over the page's, if any.</param>
    /// <param name="runs">The exo runs recorded, whose chance stands over both once one passed an exo rune of it, if the host keeps them.</param>
    /// <returns>The quote.</returns>
    public static ExoQuote Quote(int itemId, ExoListing? listing, ExoStat stat, IReadOnlyList<NaturalRange> ranges, IReadOnlyList<RuneDefinition> catalog, Func<int, long?> priceOf, ExoDefaults defaults, SmithmagicSetup? setup, ExoRuns? runs)
    {
        var chance = (double)(setup?.ExoChance ?? defaults.Chance) / 100;
        var roll = (setup?.ExoMinimumRoll ?? defaults.MinimumRoll) / 100d;

        // An exo's runs and an overmage's are kept apart by their line: an exo's is never one of the item's, an overmage's is (D651).
        var rate = runs?.RateOf(itemId, stat.Characteristic);

        return ExoQuote.Of(listing, stat, ranges, catalog, priceOf, chance > 0 ? chance : ExoRate.DefaultChance, Math.Clamp(roll, 0, 1), rate);
    }

    /// <summary>Names an exo or an overmage.</summary>
    /// <param name="localizer">The app's texts.</param>
    /// <param name="says">Names the game's characteristics.</param>
    /// <param name="stat">The exo or overmage.</param>
    /// <returns>Its name, such as « Exo PA » or « Over Vitalité ».</returns>
    public static string NameOf(Localizer localizer, GameTextFormatter says, ExoStat stat)
    {
        return stat.IsExo && Enum.IsDefined((ExoTarget)stat.Characteristic)
            ? localizer.Format("ExoStatExo", localizer["Exo" + (ExoTarget)stat.Characteristic])
            : localizer.Format("ExoStatOver", says.Characteristic(stat.Characteristic));
    }

    /// <summary>Says a margin, signed.</summary>
    /// <param name="localizer">The app's texts.</param>
    /// <param name="margin">The margin, in kamas.</param>
    /// <returns>The text, a plus before a gain.</returns>
    public static string MarginOf(Localizer localizer, long margin)
    {
        return (margin > 0 ? "+" : "") + KamasText.Of(localizer, margin);
    }

    /// <summary>Says what a quote is made of, a line each figure, and that the marketplace's tax is not counted.</summary>
    /// <param name="localizer">The app's texts.</param>
    /// <param name="says">Names the game's runes.</param>
    /// <param name="quote">The quote.</param>
    /// <param name="name">The exo's or overmage's name.</param>
    /// <param name="seenAt">When the listing was read, or <see langword="null"/> when none was.</param>
    /// <param name="now">The time now.</param>
    /// <returns>The text.</returns>
    public static string TipOf(Localizer localizer, GameTextFormatter says, ExoQuote quote, string name, DateTimeOffset? seenAt, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(quote);

        var culture = localizer.Culture;
        var minimum = quote.MinimumRoll.ToString("P0", culture);
        var lines = new List<string>
        {
            quote.Listed is { } listed
                ? localizer.Format("ExoTipListed", name, KamasText.Of(localizer, listed.Price), listed.Roll.ToString("P0", culture))
                : localizer.Format("ExoTipNoneListed", name),
            quote.Base is { } bought
                ? localizer.Format("ExoTipBase", minimum, KamasText.Of(localizer, bought.Price), bought.Roll.ToString("P0", culture))
                : localizer.Format("ExoTipNoBase", minimum),
        };

        if (quote.Rune is { } rune)
        {
            lines.Add(quote.RunePrice is { } price
                ? localizer.Format("ExoTipRune", says.Item(rune.TemplateId), KamasText.Of(localizer, price))
                : localizer.Format("ExoTipNoRunePrice", says.Item(rune.TemplateId)));
        }
        else
        {
            lines.Add(localizer["ExoTipNoRune"]);
        }

        lines.Add(quote.RestorePrice is { } restore
            ? (quote.RestoreRune is { } restoreRune ? localizer.Format("ExoTipRestore", KamasText.Of(localizer, restore), says.Item(restoreRune.TemplateId)) : localizer["ExoTipNoWeight"])
            : localizer["ExoTipNoRestore"]);

        var chance = quote.Chance.ToString("0.##%", culture);

        lines.Add(quote.Rate is { } rate
            ? localizer.Format("ExoTipChanceRuns", chance, localizer.Plural("ExoTries", rate.Attempts), localizer.Plural("ExoRuns", rate.Runs), rate.Successes)
            : localizer.Format("ExoTipChanceDefault", chance));

        if (quote.Cost is { } cost)
            lines.Add(localizer.Format("ExoTipCost", KamasText.Count(culture, quote.Attempts), KamasText.Of(localizer, cost)));

        if (quote.Margin is { } margin)
            lines.Add(localizer.Format("ExoTipMargin", MarginOf(localizer, margin), quote.MarginRate?.ToString("P0", culture) ?? "—"));

        lines.Add(localizer["ExoTipTax"]);
        lines.Add(seenAt is { } seen ? localizer.Format("ExoTipSeen", Ago.Of(localizer, "PriceSeen", seen, now)) : localizer["ExoTipNeverSeen"]);

        return string.Join('\n', lines);
    }
}
