using D3B.Bot.Fights;
using D3B.Data.Monsters;

namespace D3B.Bot.Farming;

/// <summary>Sets the fights a character won against the forecast, monster by monster and drop by drop (D611).</summary>
/// <remarks>
/// A fight's loot is the group's, not a monster's: an item that several of the group's monsters drop is counted for each of
/// them, which overstates what each brings; one only a monster drops is that monster's alone.
/// </remarks>
public static class LootCalibration
{
    /// <summary>Gets the observed and predicted drops of each monster fought.</summary>
    /// <param name="records">The character's fights won, with their loot.</param>
    /// <param name="drops">The monsters' drops.</param>
    /// <param name="bonusPercent">The bonus to drops the forecast assumes, in percent.</param>
    /// <param name="grade">The grade the forecast assumes, or <see langword="null"/> for the average.</param>
    /// <returns>A line a monster and drop, the monsters fought most first.</returns>
    public static IReadOnlyList<CalibrationLine> Of(IEnumerable<LootRecord> records, MonsterDropCatalog drops, double bonusPercent, int? grade)
    {
        ArgumentNullException.ThrowIfNull(records);
        ArgumentNullException.ThrowIfNull(drops);

        var fought = new Dictionary<int, List<LootRecord>>();

        foreach (var record in records)
        {
            foreach (var monster in record.MonsterIds.Distinct())
            {
                if (!fought.TryGetValue(monster, out var fights))
                    fought[monster] = fights = [];

                fights.Add(record);
            }
        }

        var lines = new List<CalibrationLine>();

        foreach (var (monster, fights) in fought.OrderByDescending(pair => pair.Value.Count).ThenBy(pair => pair.Key))
        {
            foreach (var drop in drops.OfMonster(monster))
            {
                var percent = DropRates.PercentOf(drop, grade);
                var observed = fights.Sum(fight => fight.Items.Where(item => item.ItemId == drop.ItemId).Sum(item => item.Quantity));
                var predicted = fights.Sum(fight => fight.MonsterIds.Count(id => id == monster) * DropRates.Chance(percent, fight.Prospection, bonusPercent, drop.ProspectionThreshold));

                lines.Add(new CalibrationLine(monster, drop.ItemId, fights.Count, (double)observed / fights.Count, predicted / fights.Count));
            }
        }

        return lines;
    }
}
