using System.Resources;
using D3B.Bot.Localization;

namespace D3B.Bot.Selling;

/// <summary>The seller's texts, in English, French and Spanish (<c>SellerTexts.resx</c>, <c>SellerTexts.fr.resx</c>, <c>SellerTexts.es.resx</c>), which the app shows in its language (D96).</summary>
internal static class SellerTexts
{
    /// <summary>Gets the activity's resources.</summary>
    public static ResourceManager Resources { get; } = new("D3B.Bot.Selling.SellerTexts", typeof(SellerTexts).Assembly);

    /// <summary>Gets one of the activity's texts.</summary>
    /// <param name="key">The text's key in the resources.</param>
    /// <returns>The text, in the language the app asks for.</returns>
    public static LocalizedText Text(string key)
    {
        return LocalizedText.From(Resources, key);
    }
}
