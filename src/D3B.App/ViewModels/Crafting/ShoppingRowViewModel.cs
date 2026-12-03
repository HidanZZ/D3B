using Avalonia.Media;

namespace D3B.App.ViewModels.Crafting;

/// <summary>An item the craft buys, against what the character's bags hold (D611).</summary>
/// <param name="Icon">Its icon.</param>
/// <param name="Name">Its name.</param>
/// <param name="Need">How many the craft needs, said.</param>
/// <param name="Have">How many the bags hold, said, or a dash without a character online.</param>
/// <param name="ToBuy">How many are left to buy, said.</param>
/// <param name="Lots">The lots that buy them, said.</param>
/// <param name="Cost">What they cost, said.</param>
/// <param name="IsCovered">Whether the bags hold enough.</param>
/// <param name="IsUnpriced">Whether a price is missing to buy them.</param>
internal sealed record ShoppingRowViewModel(IImage? Icon, string Name, string Need, string Have, string ToBuy, string Lots, string Cost, bool IsCovered, bool IsUnpriced);
