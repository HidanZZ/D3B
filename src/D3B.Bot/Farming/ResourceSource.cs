namespace D3B.Bot.Farming;

/// <summary>The monster that drops a resource the most, for the resources' view (D611).</summary>
/// <param name="ItemId">The resource.</param>
/// <param name="MonsterId">The monster.</param>
/// <param name="Drop">Its drop of the resource.</param>
/// <param name="Sources">How many of the monsters ranked drop it.</param>
public sealed record ResourceSource(int ItemId, int MonsterId, DropForecast Drop, int Sources);
