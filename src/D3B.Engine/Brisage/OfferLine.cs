namespace D3B.Engine.Brisage;

/// <summary>A line of an object listed at the marketplace, as its effect's table reads it.</summary>
/// <param name="EffectId">The effect.</param>
/// <param name="CharacteristicId">The characteristic it changes, 0 when it changes none, <see langword="null"/> for an effect the table lacks.</param>
/// <param name="IsNegative">Whether it takes from its characteristic, a malus.</param>
/// <param name="Value">Its value, <see langword="null"/> when the object gave none.</param>
public readonly record struct OfferLine(int EffectId, int? CharacteristicId, bool IsNegative, int? Value);
