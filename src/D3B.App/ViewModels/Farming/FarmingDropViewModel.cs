using Avalonia.Media;

namespace D3B.App.ViewModels.Farming;

/// <summary>A drop of a monster ranked by the farming page: its rate, how many the fights bring, its price and their worth (D598).</summary>
internal sealed record FarmingDropViewModel
{
    /// <summary>Gets the item.</summary>
    public required int ItemId { get; init; }

    /// <summary>Gets its icon, if the pack keeps one.</summary>
    public IImage? Icon { get; init; }

    /// <summary>Gets its name.</summary>
    public required string Name { get; init; }

    /// <summary>Gets the table's percentage at the grade assumed, said.</summary>
    public required string Percent { get; init; }

    /// <summary>Gets the chance one fight drops it, said.</summary>
    public required string Chance { get; init; }

    /// <summary>Gets how many the fights bring, said.</summary>
    public required string Expected { get; init; }

    /// <summary>Gets the price of one, said, or a dash.</summary>
    public required string Price { get; init; }

    /// <summary>Gets what the fights' drops of it are worth, said, or a dash.</summary>
    public required string Value { get; init; }

    /// <summary>Gets the formula with its values, for its tooltip.</summary>
    public required string Tip { get; init; }

    /// <summary>Gets whether the drop has conditions the tables state and the forecast ignores.</summary>
    public bool HasCriteria { get; init; }

    /// <summary>Gets whether the prospecting assumed is under the drop's threshold.</summary>
    public bool IsUnderThreshold { get; init; }

    /// <summary>Gets whether no price of it is known.</summary>
    public bool IsUnpriced { get; init; }
}
