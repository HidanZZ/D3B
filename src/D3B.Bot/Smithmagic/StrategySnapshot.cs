using System.Collections.Immutable;

namespace D3B.Bot.Smithmagic;

/// <summary>The workshop as the strategy reads it: the item, its magic pool in hundredths, its lines' values and the runes at hand (D615).</summary>
public sealed record StrategySnapshot
{
    /// <summary>Gets the item, by its identifier in the client's table.</summary>
    public required int TargetTemplateId { get; init; }

    /// <summary>Gets the item's own id.</summary>
    public required int TargetInstanceId { get; init; }

    /// <summary>Gets the magic pool, in hundredths of weight.</summary>
    public required int ReliquatUnits { get; init; }

    /// <summary>Gets the lines' values, by ascending characteristic.</summary>
    public ImmutableArray<LineValue> CurrentValues { get; init; } = [];

    /// <summary>Gets the runes at hand, by ascending item then stack.</summary>
    public ImmutableArray<LiveRune> LiveRunes { get; init; } = [];

    /// <summary>Gets a line's value, 0 when the item lacks it.</summary>
    /// <param name="characteristicId">The line's characteristic.</param>
    /// <returns>Its value.</returns>
    public int ValueOf(int characteristicId)
    {
        foreach (var line in CurrentValues)
        {
            if (line.CharacteristicId == characteristicId)
                return line.Value;
        }

        return 0;
    }
}
