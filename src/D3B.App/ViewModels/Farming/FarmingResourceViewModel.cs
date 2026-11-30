using Avalonia.Media;

namespace D3B.App.ViewModels.Farming;

/// <summary>A resource the monsters ranked drop, with the monster that drops it the most (D598).</summary>
/// <param name="Icon">The resource's icon.</param>
/// <param name="Name">Its name.</param>
/// <param name="MonsterIcon">The monster's icon.</param>
/// <param name="Monster">The monster's name.</param>
/// <param name="Chance">The chance one fight against it drops the resource, said.</param>
/// <param name="Expected">How many the fights bring, said.</param>
/// <param name="Price">The price of one, said.</param>
/// <param name="Value">Their worth, said.</param>
/// <param name="Sources">How many of the monsters ranked drop it, said.</param>
/// <param name="IsUnpriced">Whether no price of it is known.</param>
internal sealed record FarmingResourceViewModel(IImage? Icon, string Name, IImage? MonsterIcon, string Monster, string Chance, string Expected, string Price, string Value, string Sources, bool IsUnpriced);
