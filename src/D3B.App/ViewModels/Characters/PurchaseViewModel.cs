using Avalonia.Media;

namespace D3B.App.ViewModels.Characters;

/// <summary>A lot of runes the run bought, as the workspace lists them: the rune and its picture, how many, what it cost and when (D621).</summary>
/// <param name="Icon">The rune's picture, if the pack holds it.</param>
/// <param name="Rune">The rune's name.</param>
/// <param name="Count">How many came, said: « ×10 ».</param>
/// <param name="Paid">What it cost, said.</param>
/// <param name="Tip">The purchase, said whole with its time.</param>
internal sealed record PurchaseViewModel(IImage? Icon, string Rune, string Count, string Paid, string Tip);
