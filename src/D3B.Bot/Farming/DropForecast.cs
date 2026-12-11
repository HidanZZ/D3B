using D3B.Data.Monsters;

namespace D3B.Bot.Farming;

/// <summary>What a drop of a monster brings over the fights a forecast counts (D625).</summary>
/// <param name="Drop">The drop, as the tables give it.</param>
/// <param name="Percent">Its percentage at the grade the forecast assumes.</param>
/// <param name="Chance">The chance one fight drops it, 0 to 1.</param>
/// <param name="Expected">How many the fights drop on average.</param>
/// <param name="UnitPrice">The price of one on the marketplace, or <see langword="null"/> when none is known.</param>
public sealed record DropForecast(MonsterDrop Drop, double Percent, double Chance, double Expected, long? UnitPrice)
{
    /// <summary>Gets the item.</summary>
    public int ItemId => Drop.ItemId;

    /// <summary>Gets what the fights' drops of it are worth, or <see langword="null"/> without a price.</summary>
    public double? Value => UnitPrice is { } price ? Expected * price : null;

    /// <summary>Gets whether the character's prospecting is under the drop's threshold, so that it never drops.</summary>
    public bool IsUnderThreshold { get; init; }
}
