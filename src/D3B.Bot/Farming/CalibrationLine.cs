namespace D3B.Bot.Farming;

/// <summary>A drop of a monster the character fought: what its fights brought against what the forecast says (D625).</summary>
/// <param name="MonsterId">The monster.</param>
/// <param name="ItemId">The item it drops.</param>
/// <param name="Fights">How many of the character's fights held the monster.</param>
/// <param name="Observed">How many of the item those fights brought, on average a fight.</param>
/// <param name="Predicted">How many the forecast gives a fight, at each fight's prospecting and the number of the monster in it.</param>
public sealed record CalibrationLine(int MonsterId, int ItemId, int Fights, double Observed, double Predicted);
