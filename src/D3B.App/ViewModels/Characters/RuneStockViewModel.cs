using Avalonia.Media;

namespace D3B.App.ViewModels.Characters;

/// <summary>A rune of a line at hand for the workshop: its picture, how many the character holds, and its name and price said (D618).</summary>
/// <param name="Icon">The rune's picture, if the pack holds it.</param>
/// <param name="Count">How many the bags hold, the bank's among them once the player ticked it.</param>
/// <param name="CountText">That count, said.</param>
/// <param name="Tip">Its name, its count and its marketplace price, if known.</param>
internal sealed record RuneStockViewModel(IImage? Icon, int Count, string CountText, string Tip)
{
    /// <summary>Gets whether the character holds none.</summary>
    public bool IsEmpty => Count == 0;
}
