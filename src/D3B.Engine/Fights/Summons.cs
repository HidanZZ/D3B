using D3B.Data.Monsters;

namespace D3B.Engine.Fights;

/// <summary>The fighter a summon brings into a fight, as the server makes it from its monster's grade and its summoner.</summary>
/// <remarks>
/// <para>
/// Measured on the 57 summons of the 100 game connections of 3.7.12.12, by 8 breeds and 2 monsters (9f2): the life is the
/// grade's, plus the share its bonus names of the summoner's base life, characteristic 0, which a character holds at 50 and 5
/// a level; strength, intelligence, chance, agility and wisdom are the grade's, raised by a hundredth a level of a character
/// summoning, plus the share its bonus names of the summoner's; each other characteristic is the grade's plus that share of
/// the summoner's; the AP and range are the grade's, the MP too but never below 0; the dodge is a tenth of the agility plus
/// the grade's, the lock the same and never below 0, the dodge of AP and MP removed a tenth of the wisdom, which the server
/// gives no more, plus the grade's and the share of the summoner's. 57 of 57 lives and AP, 47 of 57 MP before they were
/// kept at 0; of every other characteristic, all but 3 of a Steamer's turret's damage bonuses, which the server gave none.
/// </para>
/// <para>A summon's level is its summoner's, as the references read it, when the summoner is a character; its grade's otherwise.</para>
/// </remarks>
public static class Summons
{
    private const int Range = 19;
    private const int MaxSummons = 26;
    private const int Dodge = 78;
    private const int Lock = 79;

    /// <summary>Gets the fighter a summon brings.</summary>
    /// <param name="summoner">Who summons it.</param>
    /// <param name="monster">Its monster.</param>
    /// <param name="grade">Its monster's grade.</param>
    /// <param name="id">Its id.</param>
    /// <param name="cell">The cell it comes on.</param>
    /// <returns>The summon, of its summoner's team, its life whole.</returns>
    public static Combatant Of(Combatant summoner, in Monster monster, in MonsterGrade grade, long id, int cell)
    {
        ArgumentNullException.ThrowIfNull(summoner);

        var stats = grade.Characteristics;
        var level = summoner.IsCharacter ? summoner.Level : 0;
        var characteristics = GradeCharacteristics.Of(grade, summoner, level);
        var life = stats.LifePoints + (stats.LifePoints * level / 100) + stats.Vitality + (summoner.Characteristic(GradeCharacteristics.BaseLife) * grade.Bonus.LifePoints / 100);
        var movement = Math.Max(0, (int)stats.MovementPoints);

        return new Combatant
        {
            Id = id,
            Team = summoner.Team,
            Cell = cell,
            Life = life,
            MaxLife = life,
            ActionPoints = stats.ActionPoints,
            MovementPoints = movement,
            RangeBonus = characteristics.GetValueOrDefault(Range),
            Lock = characteristics.GetValueOrDefault(Lock),
            Dodge = characteristics.GetValueOrDefault(Dodge),
            MaxSummons = characteristics.TryGetValue(MaxSummons, out var most) ? most : null,
            MonsterId = monster.Id,
            Grade = grade.Grade,
            MonsterProperties = monster.Properties,
            SummonerId = summoner.Id,
            Level = summoner.IsCharacter ? summoner.Level : grade.Level,
            Characteristics = characteristics,
        };
    }
}
