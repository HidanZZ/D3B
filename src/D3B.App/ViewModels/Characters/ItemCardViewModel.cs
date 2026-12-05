using Avalonia.Media;

namespace D3B.App.ViewModels.Characters;

/// <summary>An object as the game's tooltip shows it: its picture, its name, its level and type, its set and its effects (D629).</summary>
internal sealed class ItemCardViewModel
{
    /// <summary>Gets the item's picture, if the pack holds it.</summary>
    public IImage? Icon { get; init; }

    /// <summary>Gets the item's name.</summary>
    public required string Name { get; init; }

    /// <summary>Gets its level and type, such as « Niveau 172 · Bottes ».</summary>
    public string Detail { get; init; } = "";

    /// <summary>Gets the picture of its type: its smithmagic profession's.</summary>
    public IImage? TypeIcon { get; init; }

    /// <summary>Gets the name of its set, empty when it is in none.</summary>
    public string SetName { get; init; } = "";

    /// <summary>Gets its effects, in the server's order.</summary>
    public IReadOnlyList<EffectLineViewModel> Effects { get; init; } = [];

    /// <summary>Gets its first effects said short, for a card that has no room for all.</summary>
    public string Summary { get; init; } = "";

    /// <summary>Gets whether it is in a set.</summary>
    public bool HasSet => SetName.Length > 0;

    /// <summary>Gets whether it has an effect.</summary>
    public bool HasEffects => Effects.Count > 0;
}
