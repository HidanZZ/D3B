using System.Collections.Immutable;
using D3B.Data.Monsters;
using D3B.Data.Spells;
using D3B.Engine.Criteria;
using D3B.Engine.Effects;
using D3B.Engine.Fights;
using D3B.Engine.Maps;
using static D3B.Engine.Tactics.JudgeTurns;

namespace D3B.Engine.Tactics;

/// <summary>
/// The chance the enemies kill a fighter of the side playing outright before it plays again (D652): with a spell that kills
/// whatever the life left, cast from a cell they walk to, after a pull that brings the fighter to them, or by a summon they
/// bring beside it, which plays right after its summoner. It also gives where each enemy may stand ready to strike, which the
/// threat reads too (D676): once it raised its own MP, AP or range, then walked, pulled the fighter, dashed to it or
/// teleported beside it, with the AP and MP it has left.
/// </summary>
/// <remarks>
/// The four deaths of the owner's captures came at 87 to 96 % of the character's life, where the threat, in life, saw
/// nothing worth fleeing: Papa Nowel's Infantophagie, after a walk or a pull, and the Cadob'Omb's Cadeau explosif, cast at
/// once by one the Cadob' summoned. A judge of one search shares an instance; it caches what it reckons for the cells the
/// fighters stand on.
/// </remarks>
internal sealed class KillReach
{
    private const string AtOnce = "I";
    private const double Percent = 100;

    // A fighter the mask may select, its answer unknown until the turn comes, is killed half the time.
    private const double Maybe = 0.5;

    // The zones of the pack's kills about a cell reach 2 cells; one wider is searched no further.
    private const int MostZone = 3;

    // The most ways an enemy readies itself before it walks: as it stands, and its self-buffs cast alone or together (D676).
    private const int MostReadied = 4;


    private static readonly (int X, int Y)[] _beside = [(1, 0), (-1, 0), (0, 1), (0, -1)];

    private readonly SpellCatalog _spells;
    private readonly EffectActions _actions;
    private readonly CastRules _rules;
    private readonly FightMoves _moves;
    private readonly Imagination? _imagination;
    private readonly int _team;
    private readonly Dictionary<long, Arsenal> _arsenals = [];
    private readonly Dictionary<long, List<Foreseen>> _summons = [];
    private readonly Dictionary<long, double> _menace = [];
    private readonly Dictionary<Key, double> _chances = [];
    private readonly Dictionary<Key, List<Moved>> _moved = [];
    private readonly Dictionary<(long Id, int Cell, int ActionPoints, int MovementPoints, int RangeBonus), List<Combatant>> _boosted = [];
    private readonly Dictionary<Key, List<int>> _placements = [];
    private readonly List<(Combatant Fighter, CriterionAnswer Selected)> _reached = [];

    /// <summary>Initializes a new instance of the <see cref="KillReach"/> class, from the fight as the search starts.</summary>
    /// <param name="start">The fight.</param>
    /// <param name="knowledge">What the AI knows of the fighters' spells.</param>
    /// <param name="enemySummons">The summons the enemies' levels may bring, each with the levels it casts, the level that brings it and its chance.</param>
    /// <param name="spells">The pack's spells.</param>
    /// <param name="actions">What each effect does.</param>
    /// <param name="rules">The rules of a cast.</param>
    /// <param name="moves">How fighters walk.</param>
    /// <param name="imagination">What a pull does; none foreseen when null.</param>
    public KillReach(ImaginedFight start, FightKnowledge knowledge, IReadOnlyList<(Combatant Summon, ImmutableArray<SpellLevel> Levels, SpellLevel Spell, double Chance)> enemySummons, SpellCatalog spells, EffectActions actions, CastRules rules, FightMoves moves, Imagination? imagination)
    {
        _spells = spells;
        _actions = actions;
        _rules = rules;
        _moves = moves;
        _imagination = imagination;
        _team = start.Actor.Team;

        var protectedId = start.Actor.SummonerId ?? start.Actor.MasterId ?? start.ActorId;
        var guarded = start.Find(protectedId);

        foreach (var fighter in start.Fighters)
        {
            if (fighter.Team == _team || ArsenalOf(knowledge.SpellsOf(fighter.Id)) is not { } arsenal)
                continue;

            _arsenals[fighter.Id] = arsenal;

            if (guarded is not null && Selects(arsenal, fighter, guarded, start.Fighters))
                _menace[fighter.Id] = 1;
        }

        foreach (var (summon, levels, spell, chance) in enemySummons)
        {
            if (summon.SummonerId is not { } summoner || ArsenalOf(levels) is not { } arsenal)
                continue;

            if (!_summons.TryGetValue(summoner, out var foreseen))
                _summons[summoner] = foreseen = [];

            foreseen.Add(new Foreseen(spell, summon, arsenal, chance));
        }

        // A summoner whose summons kill is as menacing as the chance it brings one of them.
        foreach (var (summoner, foreseen) in _summons)
        {
            if (guarded is null)
                break;

            var most = foreseen.GroupBy(one => one.Spell.Id).Max(group => group.Where(one => Selects(one.Arsenal, one.Summon, guarded, start.Fighters)).Sum(one => one.Chance));

            if (most > 0)
                _menace[summoner] = Math.Max(_menace.GetValueOrDefault(summoner), Math.Min(1, most));
        }
    }

    /// <summary>Gets whether no enemy kills outright, readies itself, moves to a fighter or moves it, or summons one that kills.</summary>
    public bool IsEmpty => _arsenals.Count is 0 && _summons.Count is 0;

    /// <summary>Gets how much an enemy menaces the fighter the side playing protects with a kill: 1 for one that casts it, the chance it summons one that does for a summoner.</summary>
    /// <param name="enemyId">The enemy.</param>
    /// <returns>The menace, 0 for none.</returns>
    public double MenaceOf(long enemyId)
    {
        return _menace.GetValueOrDefault(enemyId);
    }

    /// <summary>Gets the chance the enemies kill a fighter outright before it plays again.</summary>
    /// <param name="fight">The fight as the fighter playing's turn ends.</param>
    /// <param name="ally">The fighter, of the side playing.</param>
    /// <param name="threatening">The enemies that play before it, every one when null.</param>
    /// <returns>The chance, from 0 to 1.</returns>
    public double Chance(ImaginedFight fight, Combatant ally, IReadOnlySet<long>? threatening)
    {
        if (!ally.IsAlive || ally.Cell is Combatant.NoCell)
            return 0;

        var spared = 1.0;

        foreach (var enemy in fight.Fighters)
        {
            if (!enemy.IsAlive || enemy.Team == _team || enemy.Cell is Combatant.NoCell || threatening?.Contains(enemy.Id) == false)
                continue;

            if (_arsenals.TryGetValue(enemy.Id, out var arsenal) && arsenal.Kills.Length > 0)
                spared *= 1 - Cached(fight, enemy, ally, 0, () => Reach(fight, enemy, ally, arsenal, moves: true));

            if (_summons.TryGetValue(enemy.Id, out var foreseen))
                spared *= 1 - Cached(fight, enemy, ally, 1, () => Summoned(fight, enemy, ally, foreseen));

            if (spared <= 0)
                return 1;
        }

        return 1 - spared;
    }

    /// <summary>
    /// Gets the fights once an enemy readied itself to strike a fighter (D676): its self-buffs that raise its AP, MP or range
    /// cast, alone or together; then, from each cell it walks to, the fighter pulled, or the enemy dashed to it or teleported
    /// beside it. Each holds where both stand then and what the enemy has left to strike with, its AP spent on the casts.
    /// </summary>
    /// <param name="fight">The fight as the fighter playing's turn ends.</param>
    /// <param name="enemy">The enemy.</param>
    /// <param name="ally">The fighter it strikes.</param>
    /// <returns>The fights, none for an enemy that neither readies itself nor moves anyone.</returns>
    public IReadOnlyList<Moved> Moves(ImaginedFight fight, Combatant enemy, Combatant ally)
    {
        return _arsenals.TryGetValue(enemy.Id, out var arsenal) ? Moves(fight, enemy, ally, arsenal) : [];
    }

    private List<Moved> Moves(ImaginedFight fight, Combatant enemy, Combatant ally, Arsenal arsenal)
    {
        if (_imagination is null || !arsenal.Readies || ally.Cell is Combatant.NoCell || enemy.Cell is Combatant.NoCell)
            return [];

        var key = KeyOf(fight, enemy, ally, 2);

        if (_moved.TryGetValue(key, out var moved))
            return moved;

        _moved[key] = moved = [];

        var start = fight with { ActorId = enemy.Id, History = CastHistory.Empty };

        foreach (var ready in Boosted(start, enemy, arsenal).Prepend(enemy))
        {
            var there = ReferenceEquals(ready, enemy) ? start : start.With(ready);

            if (!ReferenceEquals(ready, enemy))
                moved.Add(new Moved(there, ready, ally));

            // A move reaches the fighter only from a cell within its range: from farther, none is tried.
            if (arsenal.MoveRange < 0 || MapGeometry.Distance(ready.Cell, ally.Cell) > (Mobile(ready) ? Math.Max(0, ready.MovementPoints) : 0) + arsenal.MoveRange + Math.Max(0, ready.RangeBonus) + 1)
                continue;

            foreach (var (cell, left) in Cells(there, ready))
            {
                var stepped = ready with { Cell = cell, MovementPoints = left.MovementPoints, ActionPoints = left.ActionPoints };
                var at = there.With(stepped);

                foreach (var level in arsenal.Pulls)
                    Displace(at, stepped, level, ally.Cell, ally, moved);

                foreach (var level in arsenal.Dashes)
                    Displace(at, stepped, level, ally.Cell, ally, moved);

                if (arsenal.Teleports.Length is 0)
                    continue;

                // A teleport lands the enemy beside the fighter, on a free cell about it.
                var point = MapGeometry.PointOf(ally.Cell);

                foreach (var (dx, dy) in _beside)
                {
                    if (!MapGeometry.TryGetCell(new MapPoint(point.X + dx, point.Y + dy), out var beside) || !at.Map.IsWalkable(beside) || at.On(beside) is not null)
                        continue;

                    foreach (var level in arsenal.Teleports)
                        Displace(at, stepped, level, beside, ally, moved);
                }
            }
        }

        return moved;
    }

    private void Displace(ImaginedFight there, Combatant caster, SpellLevel level, int cell, Combatant ally, List<Moved> moved)
    {
        var cast = _rules.Cast(level, there.Fighters, caster);

        if (caster.ActionPoints < cast.ApCost || !SpellRange.Reaches(cast, caster.RangeBonus, caster.Cell, cell)
            || _rules.Check(there.Map, there.Fighters, there.Marks, caster, level, cell, CastHistory.Empty, there.Round + 1) is not CastRefusal.None)
        {
            return;
        }

        var after = _imagination!.Cast(there, level, cell);

        // The fighter may die of the cast that moves it: the threat then takes its whole life, a kill outright nothing more.
        if (after.Find(ally.Id) is { } target && after.Find(caster.Id) is { IsAlive: true } mover && (target.Cell != ally.Cell || mover.Cell != caster.Cell))
            moved.Add(new Moved(after, mover, target));
    }

    private List<Combatant> Boosted(ImaginedFight start, Combatant enemy, Arsenal arsenal)
    {
        // A self-buff lands on its caster alone, the same wherever the others stand: reckoned once for where the enemy stands
        // with its points, the combinations it affords in a turn kept while each raises its MP, AP or range.
        if (arsenal.Boosts.Length is 0)
            return [];

        var key = (enemy.Id, enemy.Cell, enemy.ActionPoints, enemy.MovementPoints, enemy.RangeBonus);

        if (_boosted.TryGetValue(key, out var boosted))
            return boosted;

        _boosted[key] = boosted = [];

        List<Combatant> readied = [enemy];

        foreach (var level in arsenal.Boosts)
        {
            var count = readied.Count;

            for (var index = 0; index < count && readied.Count < MostReadied; index++)
            {
                var from = readied[index];
                var there = ReferenceEquals(from, enemy) ? start : start.With(from);

                if (from.ActionPoints < _rules.Cast(level, there.Fighters, from).ApCost
                    || _rules.Check(there.Map, there.Fighters, there.Marks, from, level, from.Cell, CastHistory.Empty, there.Round + 1) is not CastRefusal.None
                    || _imagination!.Cast(there, level, from.Cell).Find(enemy.Id) is not { IsAlive: true } after)
                {
                    continue;
                }

                if (after.MovementPoints > from.MovementPoints || after.ActionPoints > from.ActionPoints || after.RangeBonus > from.RangeBonus)
                    readied.Add(after);
            }
        }

        boosted.AddRange(readied.Skip(1));

        return boosted;
    }

    /// <summary>Gets the summons an enemy may bring next turn, each with the chance it comes.</summary>
    /// <param name="summonerId">The enemy.</param>
    /// <returns>The summons, none for an enemy that summons nothing.</returns>
    public IReadOnlyList<Foreseen> SummonsOf(long summonerId)
    {
        return _summons.TryGetValue(summonerId, out var foreseen) ? foreseen : [];
    }

    /// <summary>Gets the free cells a summoner may summon on next turn with a level, from where it stands.</summary>
    /// <param name="fight">The fight as the fighter playing's turn ends.</param>
    /// <param name="summoner">The summoner.</param>
    /// <param name="level">The level that summons.</param>
    /// <returns>The cells.</returns>
    public IReadOnlyList<int> Placements(ImaginedFight fight, Combatant summoner, SpellLevel level)
    {
        var key = KeyOf(fight, summoner, summoner, 3 + level.Id);

        if (_placements.TryGetValue(key, out var cells))
            return cells;

        _placements[key] = cells = [];

        var cast = _rules.Cast(level, fight.Fighters, summoner);

        if (summoner.ActionPoints < cast.ApCost)
            return cells;

        foreach (var cell in SpellRange.Cells(cast, summoner.RangeBonus, summoner.Cell))
        {
            if (fight.Map.IsWalkable(cell) && fight.On(cell) is null
                && _rules.Check(fight.Map, fight.Fighters, fight.Marks, summoner, level, cell, CastHistory.Empty, fight.Round + 1) is CastRefusal.None)
            {
                cells.Add(cell);
            }
        }

        return cells;
    }

    private static bool Mobile(Combatant fighter)
    {
        return !fighter.IsStatic && (fighter.MonsterId is null || (fighter.MonsterProperties & MonsterProperties.CanMove) is not 0);
    }

    private static Key KeyOf(ImaginedFight fight, Combatant enemy, Combatant ally, int kind)
    {
        // The others' cells block walks and lines of sight: the key holds them all.
        var layout = new HashCode();

        foreach (var fighter in fight.Fighters)
        {
            if (fighter.IsAlive)
                layout.Add(fighter.Cell);
        }

        return new Key(enemy.Id, enemy.Cell, enemy.ActionPoints, enemy.MovementPoints, ally.Id, ally.Cell, layout.ToHashCode(), kind);
    }

    private Arsenal? ArsenalOf(ImmutableArray<SpellLevel> levels)
    {
        if (levels.IsDefaultOrEmpty)
            return null;

        var kills = new List<SpellLevel>();
        var zones = new List<int>();
        var pulls = new List<SpellLevel>();
        var dashes = new List<SpellLevel>();
        var teleports = new List<SpellLevel>();
        var boosts = new List<SpellLevel>();

        foreach (var level in levels)
        {
            var zone = -1;
            bool pulling = false, dashing = false, teleporting = false, boosting = false;

            foreach (var effect in _spells.EffectsOf(level))
            {
                if (effect.Delay is not 0 || (effect.Properties & SpellEffectProperties.ForClientOnly) is not 0 || _spells.TriggersOf(effect) != AtOnce)
                    continue;

                var action = _actions.Of(effect.EffectId);

                switch (action.Kind)
                {
                    case EffectKind.Kill:
                        zone = Math.Max(zone, Math.Min(MostZone, (int)effect.Zone.Size));
                        break;
                    case EffectKind.Pull:
                        pulling = true;
                        break;
                    case EffectKind.CasterPulled:
                        dashing = true;
                        break;
                    case EffectKind.Teleport:
                        teleporting = true;
                        break;

                    // Whether it lands on its caster the imagined cast tells (Boosted).
                    case EffectKind.Boost when action.Characteristic is ActionPoints or MovementPoints or RangeBonus:
                        boosting = true;
                        break;
                }
            }

            if (zone >= 0)
            {
                kills.Add(level);
                zones.Add(zone);
            }

            if (pulling)
                pulls.Add(level);

            if (dashing)
                dashes.Add(level);

            if (teleporting)
                teleports.Add(level);

            if (boosting)
                boosts.Add(level);
        }

        if (kills.Count is 0 && pulls.Count is 0 && dashes.Count is 0 && teleports.Count is 0 && boosts.Count is 0)
            return null;

        var reach = 0;

        for (var index = 0; index < kills.Count; index++)
            reach = Math.Max(reach, kills[index].Range + zones[index]);

        var moveRange = pulls.Concat(dashes).Concat(teleports).Select(level => (int)level.Range).DefaultIfEmpty(-1).Max();

        return new Arsenal([.. kills], [.. zones], [.. pulls], reach) { Dashes = [.. dashes], Teleports = [.. teleports], Boosts = [.. boosts], MoveRange = moveRange };
    }

    private bool Selects(Arsenal arsenal, Combatant caster, Combatant target, IReadOnlyCollection<Combatant> fighters)
    {
        foreach (var level in arsenal.Kills)
        {
            foreach (var effect in _spells.EffectsOf(level))
            {
                if (_actions.Of(effect.EffectId).Kind is EffectKind.Kill && _rules.MaskOf(effect).Selects(caster, target, fighters) is not CriterionAnswer.False)
                    return true;
            }
        }

        return false;
    }

    private double Cached(ImaginedFight fight, Combatant enemy, Combatant ally, int kind, Func<double> reckon)
    {
        var key = KeyOf(fight, enemy, ally, kind);

        if (!_chances.TryGetValue(key, out var chance))
            _chances[key] = chance = reckon();

        return chance;
    }

    private IEnumerable<KeyValuePair<int, (int MovementPoints, int ActionPoints)>> Cells(ImaginedFight fight, Combatant enemy)
    {
        if (!Mobile(enemy) || enemy.MovementPoints <= 0)
            return [new(enemy.Cell, (Math.Max(0, enemy.MovementPoints), enemy.ActionPoints))];

        return _moves.Reachable(fight.Map, fight.Fighters, enemy);
    }

    private double Reach(ImaginedFight fight, Combatant enemy, Combatant ally, Arsenal arsenal, bool moves)
    {
        var walk = Mobile(enemy) ? Math.Max(0, enemy.MovementPoints) : 0;
        var reach = arsenal.Reach + Math.Max(0, enemy.RangeBonus);
        var best = 0.0;

        if (MapGeometry.Distance(enemy.Cell, ally.Cell) <= walk + reach)
        {
            foreach (var (cell, left) in Cells(fight, enemy))
            {
                if (MapGeometry.Distance(cell, ally.Cell) > reach)
                    continue;

                var moved = enemy with { Cell = cell, MovementPoints = left.MovementPoints, ActionPoints = left.ActionPoints };
                var there = fight.With(moved);

                for (var index = 0; index < arsenal.Kills.Length; index++)
                {
                    best = Math.Max(best, Strikes(there, moved, arsenal.Kills[index], arsenal.Zones[index], ally));

                    if (best >= 1)
                        return 1;
                }
            }
        }

        if (!moves || arsenal.Kills.Length is 0)
            return best;

        // Readied, pulled or moved to, the fighter is struck from where the enemy stands, with what it has left (D652, D676).
        foreach (var moved in Moves(fight, enemy, ally, arsenal))
        {
            if (!moved.Target.IsAlive)
                continue;

            best = Math.Max(best, Reach(moved.Fight, moved.Caster, moved.Target, arsenal, moves: false));

            if (best >= 1)
                return 1;
        }

        return best;
    }

    private double Strikes(ImaginedFight fight, Combatant caster, SpellLevel level, int zone, Combatant ally)
    {
        var cast = _rules.Cast(level, fight.Fighters, caster);

        if (caster.ActionPoints < cast.ApCost)
            return 0;

        var occupied = CastRules.OccupiedBy(fight.Fighters);
        var point = MapGeometry.PointOf(ally.Cell);
        var best = 0.0;

        // The cells the level is cast on that its zone reaches the fighter from: its own, and those about it.
        for (var dx = -zone; dx <= zone; dx++)
        {
            for (var dy = Math.Abs(dx) - zone; dy <= zone - Math.Abs(dx); dy++)
            {
                if (!MapGeometry.TryGetCell(new MapPoint(point.X + dx, point.Y + dy), out var cell) || !SpellRange.Reaches(cast, caster.RangeBonus, caster.Cell, cell)
                    || _rules.Check(fight.Map, fight.Fighters, fight.Marks, caster, level, cell, CastHistory.Empty, fight.Round + 1) is not CastRefusal.None)
                {
                    continue;
                }

                best = Math.Max(best, Killed(fight, occupied, caster, level, cell, ally));

                if (best >= 1)
                    return 1;
            }
        }

        return best;
    }

    private double Killed(ImaginedFight fight, CellSet occupied, Combatant caster, SpellLevel level, int cell, Combatant ally)
    {
        var chance = 0.0;

        foreach (var effect in _spells.EffectsOf(level))
        {
            if (_actions.Of(effect.EffectId).Kind is not EffectKind.Kill || effect.Delay is not 0 || _spells.TriggersOf(effect) != AtOnce)
                continue;

            var drawn = effect.Random > 0 ? Math.Min(1, effect.Random / Percent) : 1;

            _reached.Clear();
            _rules.Reached(fight.Map, fight.Fighters, occupied, caster, effect, cell, _reached);

            foreach (var (fighter, selected) in _reached)
            {
                if (fighter.Id == ally.Id && selected is not CriterionAnswer.False)
                    chance += selected is CriterionAnswer.True ? drawn : drawn * Maybe;
            }
        }

        return Math.Min(1, chance);
    }

    private double Summoned(ImaginedFight fight, Combatant summoner, Combatant ally, List<Foreseen> foreseen)
    {
        var best = 0.0;

        // Each level summons one of its summons, by its chance; the worst placement of each is feared.
        foreach (var group in foreseen.GroupBy(one => one.Spell.Id))
        {
            var spell = group.First().Spell;
            var chance = 0.0;

            if (MapGeometry.Distance(summoner.Cell, ally.Cell) > spell.Range + Math.Max(0, summoner.RangeBonus) + group.Max(one => Math.Max(0, (int)one.Summon.MovementPoints) + one.Arsenal.Reach + MostZone))
                continue;

            foreach (var one in group)
            {
                if (one.Arsenal.Kills.Length is 0)
                    continue;

                var worst = 0.0;

                foreach (var cell in Placements(fight, summoner, spell))
                {
                    var placed = one.Summon with { Cell = cell };
                    var with = fight with { Fighters = fight.Fighters.Add(placed) };

                    worst = Math.Max(worst, Reach(with, placed, ally, one.Arsenal, moves: one.Arsenal.Readies));

                    if (worst >= 1)
                        break;
                }

                chance += one.Chance * worst;
            }

            best = Math.Max(best, Math.Min(1, chance));
        }

        return best;
    }

    /// <summary>A fight once an enemy readied itself to strike a fighter: buffed itself, pulled the fighter, dashed to it or teleported beside it (D676).</summary>
    /// <param name="Fight">The fight.</param>
    /// <param name="Caster">The enemy, where it stands with what it has left.</param>
    /// <param name="Target">The fighter, where it stands then, with what the casts took from it.</param>
    internal readonly record struct Moved(ImaginedFight Fight, Combatant Caster, Combatant Target);

    /// <summary>A summon an enemy may bring next turn.</summary>
    /// <param name="Spell">The level that brings it.</param>
    /// <param name="Summon">The summon, on no cell.</param>
    /// <param name="Arsenal">What it kills, readies itself and moves with.</param>
    /// <param name="Chance">The chance the level brings it.</param>
    internal sealed record Foreseen(SpellLevel Spell, Combatant Summon, Arsenal Arsenal, double Chance);

    /// <summary>The levels of a fighter that kill outright, with their zones' sizes, and those that ready it to strike: pulls, dashes, teleports and self-buffs.</summary>
    /// <param name="Kills">The levels that kill.</param>
    /// <param name="Zones">Each kill's zone size about its cell.</param>
    /// <param name="Pulls">The levels that pull.</param>
    /// <param name="Reach">The farthest a kill reaches from its caster's cell: its range and its zone.</param>
    internal sealed record Arsenal(ImmutableArray<SpellLevel> Kills, ImmutableArray<int> Zones, ImmutableArray<SpellLevel> Pulls, int Reach)
    {
        /// <summary>Gets the levels that move their caster towards the fighter reached, stopping beside it (1042).</summary>
        public ImmutableArray<SpellLevel> Dashes { get; init; } = [];

        /// <summary>Gets the levels that teleport their caster onto the cell cast on (4).</summary>
        public ImmutableArray<SpellLevel> Teleports { get; init; } = [];

        /// <summary>Gets the levels that may raise their caster's AP, MP or range at once (111, 128, 136 and the like).</summary>
        public ImmutableArray<SpellLevel> Boosts { get; init; } = [];

        /// <summary>Gets the farthest a pull, a dash or a teleport is cast, -1 for none.</summary>
        public int MoveRange { get; init; } = -1;

        /// <summary>Gets whether the fighter readies itself or moves anyone before it strikes.</summary>
        public bool Readies => MoveRange >= 0 || Boosts.Length > 0;
    }

    private readonly record struct Key(long EnemyId, int EnemyCell, int ActionPoints, int MovementPoints, long AllyId, int AllyCell, int Layout, int Kind);
}
