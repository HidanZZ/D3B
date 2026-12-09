namespace D3B.Bot.Fights;

/// <summary>What a character's fight brought, recorded as it ended (D622).</summary>
/// <param name="At">When the fight ended.</param>
/// <param name="MapId">The map it was fought on.</param>
/// <param name="MonsterIds">The monsters of the enemy team, one entry a monster, as the fight began.</param>
/// <param name="Items">The items the character won, and how many of each.</param>
/// <param name="Duration">How long the fight lasted, from its start to its end.</param>
/// <param name="Prospection">The team's prospection when the server said it, else the character's own, 0 when neither was known.</param>
public sealed record LootRecord(DateTimeOffset At, int MapId, IReadOnlyList<int> MonsterIds, IReadOnlyList<(int ItemId, int Quantity)> Items, TimeSpan Duration, int Prospection);
