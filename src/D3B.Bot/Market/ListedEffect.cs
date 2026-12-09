namespace D3B.Bot.Market;

/// <summary>One of a listed object's effects that is a number, as an item's line is: the effect, by its id in the client's table, and its value (D630).</summary>
/// <param name="EffectId">The effect.</param>
/// <param name="Value">Its value, as the client shows it: a malus effect's is its size, its sign in the effect.</param>
public readonly record struct ListedEffect(int EffectId, int Value);
