using D3B.Engine.Fights;
using D3B.Engine.Maps;
using D3B.Engine.Tactics;
using static D3B.Engine.Tests.Fights.TestFights;
using static D3B.Engine.Tests.Tactics.KillReachFights;

namespace D3B.Engine.Tests.Tactics;

/// <summary>
/// The four deaths at full life of the owner's captures (D652), each replayed at the plan that ended the Forgelance's turn
/// where an enemy killed it outright: the fighters on the cells the server gave, their spells as the pack gives them, on an
/// open map, the client's maps not being the repository's to keep.
/// </summary>
public sealed class OneShotDeathTests
{
    private static ImaginedFight Fight(int round, params Combatant[] fighters)
    {
        return new ImaginedFight { Map = Open(), Fighters = [.. fighters], ActorId = Hidanz, Round = round };
    }

    // Whether Papa Nowel eats the Forgelance on a cell: from a cell it walks to, beside it, or once Aspir'nenfan pulled it
    // there, as the engine imagines a pull.
    private static bool Eaten(ImaginedFight there, long papa)
    {
        var cell = there.Find(Hidanz)!.Cell;
        var eater = there.Find(papa)!;

        foreach (var (from, left) in KillTactics.Moves.Reachable(there.Map, there.Fighters, eater).Append(new(eater.Cell, (eater.MovementPoints, eater.ActionPoints))))
        {
            var moved = there.With(eater with { Cell = from, MovementPoints = left.MovementPoints, ActionPoints = left.ActionPoints }) with { ActorId = papa };

            if (MapGeometry.Distance(from, cell) is 1)
                return true;

            if (KillTactics.Rules.Check(moved.Map, moved.Fighters, moved.Actor, LevelOf(AspirNenfan), cell, CastHistory.Empty, moved.Round) is not CastRefusal.None)
                continue;

            if (MapGeometry.Distance(from, KillTactics.Imagination.Cast(moved, LevelOf(AspirNenfan), cell).Find(Hidanz)!.Cell) is 1)
                return true;
        }

        return false;
    }

    [Fact]
    public void TheForgelanceEndsNoTurnWherePapaNowelPullsAndEatsIt()
    {
        // 2026-12-03 19:52, map 66850820, round 1: the Forgelance walked 401 to 343 and struck 271 with Fer Rouge; Papa Nowel
        // walked 258 to 285, pulled it to 299 with Aspir'nenfan and ate it. The monster on 271, which barred Papa Nowel's
        // way, died before it played, to an ally's summon: here it is left with the life Fer Rouge takes.
        var fight = Fight(
            1,
            Forgelance(401, 7, 5),
            Monster(-7, PapaNowel, 258, 3900, 10, 2),
            Monster(-8, 2622, 270, 2500, 10, 4),
            Monster(-9, 840, 311, 2500, 10, 4),
            Monster(-10, 845, 271, 250, 10, 4),
            Monster(-11, 880, 330, 1000, 6, 3, summoner: -7));
        var knowledge = Knowledge(fight, (Hidanz, [FerRouge]), (-7, [Infantophagie, AspirNenfan, Engluement]));

        var plan = KillTactics.Plan(fight, knowledge, TacticWeights.Default, TurnSearchLimits.Default with { Clock = new TickingClock(TimeSpan.Zero) });
        var end = End(fight, plan);

        Assert.False(Eaten(end, -7), $"The turn ends on {end.Actor.Cell}: {string.Join(", ", plan.Actions)}.");
    }

    [Fact]
    public void TheForgelanceWalksOutOfTheCadobOmbsBlastWhenACellIsSafe()
    {
        // 2026-12-03 23:38, map 66196740, round 5: after its swaps, the Forgelance stood on 399 and walked to 384, beside the
        // Cadob'Omb on 371, which blew up as its next turn began. The Cadob'Omb on 386 blows up as far, the Cadob' on 373
        // brings a third about it.
        var fight = Fight(
            5,
            Forgelance(399, 0, 4),
            Monster(-3, Cadob, 373, 2800, 11, 5),
            Monster(-16, CadobOmb, 386, 1400, 10, 1, summoner: -3),
            Monster(-19, CadobOmb, 371, 800, 10, 1, summoner: -3));
        var knowledge = Knowledge(fight, (Hidanz, [FerRouge, Vajra]), (-3, [InvocationDeCadob, SurpriseDrainante, SurpriseEmpoisonnante]), (-16, [CadeauExplosif]), (-19, [CadeauExplosif]));

        var plan = KillTactics.Plan(fight, knowledge, TacticWeights.Default, TurnSearchLimits.Default with { Clock = new TickingClock(TimeSpan.Zero) });
        var end = End(fight, plan);

        Assert.False(Within(end.Actor.Cell, 371, 3) || Within(end.Actor.Cell, 386, 3) || Within(end.Actor.Cell, 373, 4), $"The turn ends on {end.Actor.Cell}: {string.Join(", ", plan.Actions)}.");
    }

    [Fact]
    public void TheForgelanceTeleportsNoWherePapaNowelWalksBesideIt()
    {
        // 2026-12-07 20:16, map 66850820, round 1: having walked 387 to 343 and struck 271 with Fer Rouge, the Forgelance
        // teleported to 285 with Vajra, its steal on the three monsters about it, two cells from Papa Nowel, which walked to 271
        // and ate it. The Vajra's steal killed the monster on 271, which barred Papa Nowel's way: it is left with that life.
        var fight = Fight(
            1,
            Forgelance(343, 4, 0),
            Monster(-2, PapaNowel, 258, 3900, 10, 2),
            Monster(-3, 2622, 270, 2500, 10, 4),
            Monster(-4, 840, 311, 2500, 10, 4),
            Monster(-5, 845, 271, 120, 10, 4),
            Monster(-6, 880, 302, 1000, 6, 3, summoner: -2));
        var knowledge = Knowledge(fight, (Hidanz, [Vajra]), (-2, [Infantophagie, AspirNenfan, Engluement]));

        var plan = KillTactics.Plan(fight, knowledge, TacticWeights.Default, TurnSearchLimits.Default with { Clock = new TickingClock(TimeSpan.Zero) });
        var end = End(fight, plan);

        Assert.False(Eaten(end, -2), $"The turn ends on {end.Actor.Cell}: {string.Join(", ", plan.Actions)}.");
    }

    [Fact]
    public void TheForgelanceTeleportsNoWhereTheCadobSummonsACadobOmbBesideIt()
    {
        // 2026-12-09 22:29, map 66324484, round 1: having walked 233 to 259 and struck 326 with Fer Rouge, the Forgelance
        // teleported to 313 with Vajra, beside the Cadob' on 326, which summoned a Cadob'Omb on 341 as its turn began: the
        // Cadob'Omb blew up at once.
        var fight = Fight(
            1,
            Forgelance(259, 4, 1),
            Monster(-2, 839, 396, 2500, 10, 4),
            Monster(-3, 869, 454, 4700, 11, 5),
            Monster(-4, Cadob, 326, 4500, 11, 5),
            Monster(-5, 3109, 424, 2500, 10, 4),
            Monster(-6, CadobImbo, 340, 1400, 10, 4, summoner: -4));
        var knowledge = Knowledge(fight, (Hidanz, [Vajra]), (-4, [InvocationDeCadob, SurpriseDrainante, SurpriseEmpoisonnante]));

        var plan = KillTactics.Plan(fight, knowledge, TacticWeights.Default, TurnSearchLimits.Default with { Clock = new TickingClock(TimeSpan.Zero) });
        var end = End(fight, plan);

        // The Cadob' summons beside it, its Cadob'Omb walks a cell and blows up in a circle of 2.
        Assert.False(Within(end.Actor.Cell, 326, 4), $"The turn ends on {end.Actor.Cell}: {string.Join(", ", plan.Actions)}.");
    }
}
