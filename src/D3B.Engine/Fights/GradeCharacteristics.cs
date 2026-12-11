using System.Collections.Immutable;
using D3B.Data.Monsters;
using D3B.Engine.Effects;

namespace D3B.Engine.Fights;

/// <summary>The characteristics a monster's grade gives its fighter, as the server makes them, by the ids the effects' formulas read.</summary>
/// <remarks>
/// <para>
/// Measured on the 1,066 fights of the captures of 2026-12-11 (D675): the characteristics the server gives a monster from the
/// fight's start on are its grade's, every one of 27 grades on strength, intelligence, chance, agility, power, damage, its
/// elements' damage and resistances, range, critical hits, AP, MP and life; its lock is a tenth of its agility plus its
/// grade's, as a summon's is. Before the fight starts, the server shows a monster with none of them.
/// </para>
/// <para>
/// A summon's are measured on the 57 summons of 3.7.12.12 (9f2): its grade's primary characteristics are raised by a hundredth a
/// level of a character summoning it, and each takes the share its grade's bonus names of its summoner's.
/// </para>
/// </remarks>
public static class GradeCharacteristics
{
    /// <summary>The id of a fighter's base life, which a summon takes a share of.</summary>
    public const int BaseLife = 0;

    private const int Vitality = 11;
    private const int ApDodge = 27;
    private const int MpDodge = 28;
    private const int Range = 19;
    private const int MaxSummons = 26;
    private const int Dodge = 78;
    private const int Lock = 79;
    private const int CriticalDamageReduction = 87;

    /// <summary>Gets the characteristics a monster's grade gives a monster fighting on its own, no summon.</summary>
    /// <param name="grade">Its grade.</param>
    /// <returns>Its characteristics by id, those at 0 left out.</returns>
    public static ImmutableSortedDictionary<int, int> Of(in MonsterGrade grade)
    {
        return Of(grade, null, 0);
    }

    /// <summary>Gets the characteristics a monster's grade gives a fighter, raised by a level and shared from its summoner.</summary>
    /// <param name="grade">Its grade.</param>
    /// <param name="summoner">Who summoned it, or null for a monster fighting on its own.</param>
    /// <param name="level">The level its primary characteristics are raised by a hundredth of each: a summoning character's, else 0.</param>
    /// <returns>Its characteristics by id, those at 0 left out.</returns>
    public static ImmutableSortedDictionary<int, int> Of(in MonsterGrade grade, Combatant? summoner, int level)
    {
        var stats = grade.Characteristics;
        var bonus = grade.Bonus;
        var characteristics = ImmutableSortedDictionary.CreateBuilder<int, int>();

        int Scaled(int value)
        {
            return value + (value * level / 100);
        }

        int Shared(int id, int share)
        {
            return summoner is null ? 0 : summoner.Characteristic(id) * share / 100;
        }

        void Set(int id, int value)
        {
            if (value is not 0)
                characteristics[id] = value;
        }

        Set(Vitality, stats.Vitality);
        Set(FightCharacteristic.Strength, Scaled(stats.Strength) + Shared(FightCharacteristic.Strength, bonus.Strength));
        Set(FightCharacteristic.Intelligence, Scaled(stats.Intelligence) + Shared(FightCharacteristic.Intelligence, bonus.Intelligence));
        Set(FightCharacteristic.Chance, Scaled(stats.Chance) + Shared(FightCharacteristic.Chance, bonus.Chance));
        Set(FightCharacteristic.Agility, Scaled(stats.Agility) + Shared(FightCharacteristic.Agility, bonus.Agility));
        Set(FightCharacteristic.AllDamageBonus, stats.DamageBonus + Shared(FightCharacteristic.AllDamageBonus, bonus.DamageBonus));
        Set(FightCharacteristic.CriticalHits, stats.CriticalHitBonus + Shared(FightCharacteristic.CriticalHits, bonus.CriticalHitBonus));
        Set(Range, stats.RangeBonus + Shared(Range, bonus.RangeBonus));
        Set(FightCharacteristic.Power, stats.PercentDamageBonus + Shared(FightCharacteristic.Power, bonus.PercentDamageBonus));
        Set(MaxSummons, stats.MaxSummon + Shared(MaxSummons, bonus.MaxSummon));
        Set(FightCharacteristic.HealBonus, stats.HealBonus + Shared(FightCharacteristic.HealBonus, bonus.HealBonus));
        Set(FightCharacteristic.PushDamageBonus, stats.PushDamageBonus + Shared(FightCharacteristic.PushDamageBonus, bonus.PushDamageBonus));
        Set(FightCharacteristic.PushDamageReduction, stats.PushDamageReduction + Shared(FightCharacteristic.PushDamageReduction, bonus.PushDamageReduction));
        Set(FightCharacteristic.CriticalDamageBonus, stats.CriticalDamageBonus + Shared(FightCharacteristic.CriticalDamageBonus, bonus.CriticalDamageBonus));
        Set(CriticalDamageReduction, stats.CriticalDamageReduction + Shared(CriticalDamageReduction, bonus.CriticalDamageReduction));

        // Earth, fire, water, air, then neutral, as the ids follow each other from earth's.
        ReadOnlySpan<(int Grade, int Bonus)> resists = [(stats.ReductionEarth, bonus.ReductionEarth), (stats.ReductionFire, bonus.ReductionFire), (stats.ReductionWater, bonus.ReductionWater), (stats.ReductionAir, bonus.ReductionAir), (stats.ReductionNeutral, bonus.ReductionNeutral)];
        ReadOnlySpan<(int Grade, int Bonus)> reductions = [(stats.ReductionEarthFlat, bonus.ReductionEarthFlat), (stats.ReductionFireFlat, bonus.ReductionFireFlat), (stats.ReductionWaterFlat, bonus.ReductionWaterFlat), (stats.ReductionAirFlat, bonus.ReductionAirFlat), (stats.ReductionNeutralFlat, bonus.ReductionNeutralFlat)];
        ReadOnlySpan<(int Grade, int Bonus)> damages = [(stats.EarthDamageBonus, bonus.EarthDamageBonus), (stats.FireDamageBonus, bonus.FireDamageBonus), (stats.WaterDamageBonus, bonus.WaterDamageBonus), (stats.AirDamageBonus, bonus.AirDamageBonus), (stats.NeutralDamageBonus, bonus.NeutralDamageBonus)];

        for (var element = 0; element < 5; element++)
        {
            Set(FightCharacteristic.EarthResistPercent + element, resists[element].Grade + Shared(FightCharacteristic.EarthResistPercent + element, resists[element].Bonus));
            Set(FightCharacteristic.EarthReduction + element, reductions[element].Grade + Shared(FightCharacteristic.EarthReduction + element, reductions[element].Bonus));
            Set(FightCharacteristic.EarthDamageBonus + element, damages[element].Grade + Shared(FightCharacteristic.EarthDamageBonus + element, damages[element].Bonus));
        }

        var agility = Scaled(stats.Agility) + Shared(FightCharacteristic.Agility, bonus.Agility);
        var wisdom = Scaled(stats.Wisdom);

        Set(ApDodge, (wisdom / 10) + stats.ApLostDodge + Shared(ApDodge, bonus.Wisdom));
        Set(MpDodge, (wisdom / 10) + stats.MpLostDodge + Shared(MpDodge, bonus.Wisdom));
        Set(Dodge, (agility / 10) + stats.TackleEvade);
        Set(Lock, Math.Max(0, (agility / 10) + stats.TackleBonus));

        return characteristics.ToImmutable();
    }
}
