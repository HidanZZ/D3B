using System.Collections.Immutable;
using D3B.Data.Monsters;
using D3B.Engine.Effects;
using D3B.Engine.Fights;
using D3B.Protocol.Game;

namespace D3B.Bot.Fights;

/// <summary>The fight's fighters as <c>D3B.Engine</c>'s rules and effects see them, from what the server said of each.</summary>
/// <remarks>
/// The bot's fight state feeds the engine (D13, D185): each fighter's cell, team, AP and MP, life, characteristics as the
/// server gave them, completed by what else is known of them where it gave none (D675), states and spells' modifiers from its buffs and those buffs by the spell that gave each, and for a
/// monster its properties from the pack.
/// </remarks>
public static class FightCombatants
{
    private const int Range = 19;
    private const int MaxSummons = 26;
    private const int Dodge = 78;
    private const int Lock = 79;
    private const int MultiplyReceivedDamage = 1163;
    private const int ReduceReceivedDamage = 105;

    /// <summary>Gets every fighter of a fight as the engine sees it.</summary>
    /// <param name="fight">The fight's state.</param>
    /// <param name="monsters">The pack's monsters, which say whether a monster moves and tackles.</param>
    /// <returns>The fighters, in the order of their ids.</returns>
    public static ImmutableArray<Combatant> Of(FightState fight, MonsterCatalog monsters)
    {
        ArgumentNullException.ThrowIfNull(fight);
        ArgumentNullException.ThrowIfNull(monsters);

        return [.. fight.Fighters.Values.Select(fighter => Of(fighter, monsters))];
    }

    /// <summary>Gets a fighter as the engine sees it, a monster with its grade's characteristics where the server gave none.</summary>
    /// <param name="fighter">The fighter, as the fight's state holds it.</param>
    /// <param name="monsters">The pack's monsters, which say whether a monster moves and tackles, and its grade's characteristics.</param>
    /// <returns>The fighter as a combatant.</returns>
    /// <remarks>
    /// The server shows a fighter before the fight starts with its AP, MP, life and resistances only; from the fight's start on,
    /// it gives a monster its grade's characteristics (D675). A summon's come with it as it is summoned (9f2).
    /// </remarks>
    public static Combatant Of(Fighter fighter, MonsterCatalog monsters)
    {
        ArgumentNullException.ThrowIfNull(fighter);
        ArgumentNullException.ThrowIfNull(monsters);

        var known = fighter is { SummonerId: null, MonsterId: { } id, Grade: { } grade } && monsters.TryGetGrade(id, grade, out var found) ? GradeCharacteristics.Of(found) : ImmutableSortedDictionary<int, int>.Empty;

        return Of(fighter, monsters, known);
    }

    /// <summary>Gets a fighter as the engine sees it, with what else is known of its characteristics where the server's fight messages left them out.</summary>
    /// <param name="fighter">The fighter, as the fight's state holds it.</param>
    /// <param name="monsters">The pack's monsters, which say whether a monster moves and tackles.</param>
    /// <param name="known">Its characteristics known apart from the fight's, by id, such as those the server gives the character out of fights.</param>
    /// <returns>The fighter as a combatant; a characteristic the fight gave is the fight's.</returns>
    public static Combatant Of(Fighter fighter, MonsterCatalog monsters, ImmutableSortedDictionary<int, int> known)
    {
        ArgumentNullException.ThrowIfNull(fighter);
        ArgumentNullException.ThrowIfNull(monsters);
        ArgumentNullException.ThrowIfNull(known);

        var properties = fighter.MonsterId is { } id && monsters.TryGetMonster(id, out var monster) ? monster.Properties : default;
        var characteristics = Merged(fighter.Characteristics, known);

        return new Combatant
        {
            Id = fighter.Id,
            Team = (int)fighter.Team,
            Cell = fighter.IsAlive && fighter.Cell is { } cell ? cell : Combatant.NoCell,
            IsAlive = fighter.IsAlive,
            ActionPoints = fighter.ActionPoints,
            MovementPoints = fighter.MovementPoints,
            RangeBonus = characteristics.GetValueOrDefault(Range),
            Lock = characteristics.GetValueOrDefault(Lock),
            Dodge = characteristics.GetValueOrDefault(Dodge),
            Life = fighter.Life,
            MaxLife = fighter.MaxLife,
            MaxSummons = characteristics.TryGetValue(MaxSummons, out var summons) ? summons : null,
            BreedId = fighter.BreedId,
            MonsterId = fighter.MonsterId,
            Grade = fighter.Grade,
            MonsterProperties = properties,
            SummonerId = fighter.SummonerId,
            MasterId = fighter.MasterId,
            CarrierId = fighter.CarrierId,
            States = fighter.States,
            Modifiers = fighter.Modifiers,
            Buffs = [.. fighter.Buffs.Where(buff => buff.Kind is FightBuffKind.Boost or FightBuffKind.State or FightBuffKind.SpellModifier || buff.ActionId is MultiplyReceivedDamage or ReduceReceivedDamage).Select(Held)],
            ReceivedDamageShares = [.. fighter.Buffs.Where(buff => buff.ActionId is MultiplyReceivedDamage).Select(buff => buff.Value)],

            // Measured on the captures of 3.7.14.18: a monster's buff of 105 names its points by its parameter, the effect's value.
            ReceivedDamageReduction = fighter.Buffs.Where(buff => buff.ActionId is ReduceReceivedDamage).Sum(buff => EffectFormulas.Reduction(buff.Parameter, fighter.Level ?? 0)),
            Level = fighter.Level ?? 0,
            Characteristics = characteristics,
        };
    }

    private static ImmutableSortedDictionary<int, int> Merged(ImmutableSortedDictionary<int, int> shown, ImmutableSortedDictionary<int, int> known)
    {
        if (known.IsEmpty)
            return shown;

        var merged = shown.ToBuilder();

        foreach (var (id, value) in known)
        {
            if (!merged.ContainsKey(id))
                merged[id] = value;
        }

        return merged.ToImmutable();
    }

    private static HeldBuff Held(FightBuff buff)
    {
        // A state's buff names its state by its parameter (D193).
        return buff.Kind is FightBuffKind.State ? new HeldBuff(buff.SpellId, buff.ActionId, buff.Parameter, CasterId: buff.SourceId) : new HeldBuff(buff.SpellId, buff.ActionId, buff.Value, buff.Parameter, buff.SourceId);
    }
}
