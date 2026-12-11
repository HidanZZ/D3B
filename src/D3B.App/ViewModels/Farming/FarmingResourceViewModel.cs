using Avalonia.Media;

namespace D3B.App.ViewModels.Farming;

/// <summary>A resource the monsters ranked drop, with the monster that drops it the most, and how much of it the marketplace sells (D625, D627).</summary>
internal sealed record FarmingResourceViewModel
{
    /// <summary>Gets the resource.</summary>
    public required int ItemId { get; init; }

    /// <summary>Gets its icon.</summary>
    public IImage? Icon { get; init; }

    /// <summary>Gets its name.</summary>
    public required string Name { get; init; }

    /// <summary>Gets the monster's icon.</summary>
    public IImage? MonsterIcon { get; init; }

    /// <summary>Gets the monster's name.</summary>
    public required string Monster { get; init; }

    /// <summary>Gets the chance one fight against it drops the resource, said.</summary>
    public required string Chance { get; init; }

    /// <summary>Gets how many the fights bring, said.</summary>
    public required string Expected { get; init; }

    /// <summary>Gets the price of one, said.</summary>
    public required string Price { get; init; }

    /// <summary>Gets their worth, said.</summary>
    public required string Value { get; init; }

    /// <summary>Gets how many of the monsters ranked drop it, said.</summary>
    public required string Sources { get; init; }

    /// <summary>Gets how much of it the marketplace sells.</summary>
    public required FarmingVolumeViewModel Volume { get; init; }

    /// <summary>Gets whether no price of it is known.</summary>
    public bool IsUnpriced { get; init; }
}
