using System.Resources;
using D3B.Bot.Localization;

namespace D3B.Bot.Smithmagic;

/// <summary>The smithmagic activity's texts, in English, French and Spanish (<c>SmithmagicTexts.resx</c>, <c>SmithmagicTexts.fr.resx</c>, <c>SmithmagicTexts.es.resx</c>), which the app shows in its language (D96).</summary>
internal static class SmithmagicTexts
{
    /// <summary>Gets the activity's resources.</summary>
    public static ResourceManager Resources { get; } = new("D3B.Bot.Smithmagic.SmithmagicTexts", typeof(SmithmagicTexts).Assembly);

    /// <summary>Gets one of the activity's texts.</summary>
    /// <param name="key">The text's key in the resources.</param>
    /// <returns>The text, in the language the app asks for.</returns>
    public static LocalizedText Text(string key)
    {
        return LocalizedText.From(Resources, key);
    }
}
