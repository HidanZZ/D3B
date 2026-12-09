using D3B.Data.Monsters;

namespace D3B.Bot.Farming;

/// <summary>Ranks the monsters by what fighting them brings, each fight against a group holding exactly one of them (D623).</summary>
/// <remarks>
/// No group is drawn at random: a fight is one of the monster, so that a drop of chance p comes p × N times over N fights.
/// The value is that count times the marketplace's price of one; the ranking the value, then the monster's id.
/// </remarks>
public static class FarmingForecasts
{
    /// <summary>Forecasts one monster.</summary>
    /// <param name="monsterId">The monster.</param>
    /// <param name="drops">Its drops.</param>
    /// <param name="inputs">What the forecast assumes.</param>
    /// <param name="unitPrice">The price of one of an item, or <see langword="null"/> when none is known.</param>
    /// <returns>The forecast.</returns>
    public static MonsterForecast Of(int monsterId, IEnumerable<MonsterDrop> drops, FarmingInputs inputs, Func<int, long?> unitPrice)
    {
        ArgumentNullException.ThrowIfNull(drops);
        ArgumentNullException.ThrowIfNull(inputs);
        ArgumentNullException.ThrowIfNull(unitPrice);

        var forecasts = drops.Select(drop =>
        {
            var percent = DropRates.PercentOf(drop, inputs.Grade);
            var chance = DropRates.Chance(percent, inputs.Prospecting, inputs.BonusPercent, drop.ProspectionThreshold);

            return new DropForecast(drop, percent, chance, DropRates.Expected(chance, inputs.Fights, drop.MaxPerFight), unitPrice(drop.ItemId))
            {
                IsUnderThreshold = inputs.Prospecting < drop.ProspectionThreshold,
            };
        });

        return new MonsterForecast(monsterId, inputs.Fights, [.. forecasts.OrderByDescending(drop => drop.Value.HasValue).ThenByDescending(drop => drop.Value ?? 0).ThenByDescending(drop => drop.Expected).ThenBy(drop => drop.ItemId)]);
    }

    /// <summary>Forecasts monsters and ranks them, the most worth first.</summary>
    /// <remarks>A drop the game puts conditions on (a quest's, an event's) is left out: farming cannot count on it.</remarks>
    /// <param name="drops">The drops of every monster.</param>
    /// <param name="monsterIds">The monsters to rank.</param>
    /// <param name="inputs">What the forecast assumes.</param>
    /// <param name="unitPrice">The price of one of an item, or <see langword="null"/> when none is known.</param>
    /// <returns>Those that drop something without conditions, ranked.</returns>
    public static IReadOnlyList<MonsterForecast> Rank(MonsterDropCatalog drops, IEnumerable<int> monsterIds, FarmingInputs inputs, Func<int, long?> unitPrice)
    {
        ArgumentNullException.ThrowIfNull(drops);
        ArgumentNullException.ThrowIfNull(monsterIds);

        return [.. monsterIds.Distinct()
            .Select(monster => (Monster: monster, Drops: drops.OfMonster(monster).Where(drop => !drop.HasCriteria).ToList()))
            .Where(monster => monster.Drops.Count > 0)
            .Select(monster => Of(monster.Monster, monster.Drops, inputs, unitPrice))
            .OrderByDescending(forecast => forecast.Value)
            .ThenBy(forecast => forecast.MonsterId)];
    }

    /// <summary>Finds, for each resource the monsters drop, the one that drops it the most.</summary>
    /// <param name="ranked">The monsters' forecasts.</param>
    /// <returns>A resource each, the most worth first, then those without a price by count.</returns>
    public static IReadOnlyList<ResourceSource> BestByResource(IEnumerable<MonsterForecast> ranked)
    {
        ArgumentNullException.ThrowIfNull(ranked);

        return [.. ranked
            .SelectMany(forecast => forecast.Drops.Where(drop => drop.Chance > 0).Select(drop => (forecast.MonsterId, Drop: drop)))
            .GroupBy(pair => pair.Drop.ItemId)
            .Select(item =>
            {
                var best = item.OrderByDescending(pair => pair.Drop.Expected).ThenBy(pair => pair.MonsterId).First();

                return new ResourceSource(item.Key, best.MonsterId, best.Drop, item.Count());
            })
            .OrderByDescending(source => source.Drop.Value.HasValue)
            .ThenByDescending(source => source.Drop.Value ?? 0)
            .ThenByDescending(source => source.Drop.Expected)
            .ThenBy(source => source.ItemId)];
    }
}
