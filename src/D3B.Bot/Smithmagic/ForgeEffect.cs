namespace D3B.Bot.Smithmagic;

/// <summary>One of the item's effects as the server sent it (D590).</summary>
/// <param name="EffectId">The effect, by its identifier in the client's table.</param>
/// <param name="Value">Its value when it is a number; none for an effect of another kind.</param>
/// <param name="IsComplex">Whether it holds something other than a number, such as a weapon's damage roll.</param>
public readonly record struct ForgeEffect(int EffectId, int? Value, bool IsComplex = false);
