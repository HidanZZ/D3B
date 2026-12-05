using System.Globalization;
using System.Text.RegularExpressions;

namespace D3B.App.ViewModels;

/// <summary>Fills an effect's description of the pack's texts with an item's value, as the game's tooltip shows it (D629).</summary>
/// <remarks>
/// A description such as <c>#1{{~1~2 à }}#2 Vitalité</c> says a range from #1 to #2 when its values differ; an item's effect has
/// one value, so the range's part and #2 go. <c>{{~ps}}</c> adds its letters when the value is above one, <c>{{~zs}}</c> when it
/// is zero; any other part between braces is the client's and goes.
/// </remarks>
internal static partial class EffectTemplate
{
    /// <summary>Fills a description with a value.</summary>
    /// <param name="template">The description, from the pack's texts.</param>
    /// <param name="value">The value, without its sign: the description writes a malus's.</param>
    /// <param name="culture">The language the value is written in.</param>
    /// <returns>The line.</returns>
    public static string Fill(string template, int value, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(template);

        var filled = Part().Replace(template, part => part.Groups["kind"].Value switch
        {
            "p" when value > 1 => part.Groups["text"].Value,
            "z" when value == 0 => part.Groups["text"].Value,
            _ => "",
        });

        filled = filled.Replace("#1", value.ToString("N0", culture), StringComparison.Ordinal);
        filled = Placeholder().Replace(filled, "");

        return Spaces().Replace(filled, " ").Trim();
    }

    [GeneratedRegex(@"\{\{~(?<kind>[a-z0-9])(?<text>[^}]*)\}\}", RegexOptions.CultureInvariant)]
    private static partial Regex Part();

    [GeneratedRegex(@"#\d", RegexOptions.CultureInvariant)]
    private static partial Regex Placeholder();

    [GeneratedRegex(@"\s{2,}", RegexOptions.CultureInvariant)]
    private static partial Regex Spaces();
}
