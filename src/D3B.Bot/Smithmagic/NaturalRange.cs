namespace D3B.Bot.Smithmagic;

/// <summary>An item's line as the game rolls it: its characteristic and the least and most it rolls (D617).</summary>
/// <param name="CharacteristicId">The characteristic.</param>
/// <param name="Minimum">The least it rolls; below 0 for a malus.</param>
/// <param name="Maximum">The most it rolls; 0 when it rolls one value, its minimum.</param>
public readonly record struct NaturalRange(int CharacteristicId, int Minimum, int Maximum);
