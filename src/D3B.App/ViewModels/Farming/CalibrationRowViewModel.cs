using Avalonia.Media;

namespace D3B.App.ViewModels.Farming;

/// <summary>A drop of a monster the character fought: what its fights brought a fight against the forecast (D625).</summary>
/// <param name="MonsterIcon">The monster's icon.</param>
/// <param name="Monster">The monster's name.</param>
/// <param name="ItemIcon">The item's icon.</param>
/// <param name="Item">The item's name.</param>
/// <param name="Fights">How many fights held the monster, said.</param>
/// <param name="Observed">How many the fights brought on average, said.</param>
/// <param name="Predicted">How many the forecast gives a fight, said.</param>
/// <param name="Ratio">The observed over the predicted, said.</param>
/// <param name="IsOff">Whether they differ by more than half.</param>
internal sealed record CalibrationRowViewModel(IImage? MonsterIcon, string Monster, IImage? ItemIcon, string Item, string Fights, string Observed, string Predicted, string Ratio, bool IsOff);
