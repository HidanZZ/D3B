using System.Resources;
using D3B.Bot.Localization;

namespace D3B.Bot.Market;

/// <summary>The marketplaces' trips' texts, in English, French and Spanish (<c>MarketTexts.resx</c>, <c>MarketTexts.fr.resx</c>, <c>MarketTexts.es.resx</c>), which the app shows in its language (D96, D624).</summary>
internal static class MarketTexts
{
    /// <summary>Gets the texts' resources.</summary>
    public static ResourceManager Resources { get; } = new("D3B.Bot.Market.MarketTexts", typeof(MarketTexts).Assembly);

    /// <summary>Gets one of the texts.</summary>
    /// <param name="key">The text's key in the resources.</param>
    /// <returns>The text, in the language the app asks for.</returns>
    public static LocalizedText Text(string key)
    {
        return LocalizedText.From(Resources, key);
    }
}
