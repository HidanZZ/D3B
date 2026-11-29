namespace D3B.Bot.Smithmagic;

/// <summary>A line's value now.</summary>
/// <param name="CharacteristicId">The characteristic.</param>
/// <param name="Value">Its value.</param>
public readonly record struct LineValue(int CharacteristicId, int Value);
