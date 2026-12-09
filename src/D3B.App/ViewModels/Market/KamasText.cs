using System.Globalization;
using D3B.App.Localization;

namespace D3B.App.ViewModels.Market;

/// <summary>Writes kamas as the craft and farming pages show them (D623).</summary>
internal static class KamasText
{
    /// <summary>Writes an amount of kamas in full, such as « 12 400 K ».</summary>
    /// <param name="localizer">The app's texts.</param>
    /// <param name="kamas">The amount.</param>
    /// <returns>The text.</returns>
    public static string Of(Localizer localizer, double kamas)
    {
        return localizer.Format("KamasAmount", (long)Math.Round(kamas));
    }

    /// <summary>Writes a count that may be fractional, such as an expected number of drops.</summary>
    /// <param name="culture">The language's culture.</param>
    /// <param name="count">The count.</param>
    /// <returns>The text: whole from 100, two decimals under 1.</returns>
    public static string Count(CultureInfo culture, double count)
    {
        return count switch
        {
            >= 100 => count.ToString("N0", culture),
            >= 1 => count.ToString("0.#", culture),
            _ => count.ToString("0.##", culture),
        };
    }
}
