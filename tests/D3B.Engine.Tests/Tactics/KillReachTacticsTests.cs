using D3B.Engine.Fights;
using D3B.Engine.Tactics;
using static D3B.Engine.Tests.Fights.TestFights;
using static D3B.Engine.Tests.Tactics.KillReachFights;

namespace D3B.Engine.Tests.Tactics;

/// <summary>The kills outright the judge fears where a turn ends (D652): cast from where the enemy walks, after a pull, by a summon it brings.</summary>
public sealed class KillReachTacticsTests
{
    private static ImaginedFight Fight(params Combatant[] fighters)
    {
        return new ImaginedFight { Map = Open(), Fighters = [.. fighters], ActorId = Hidanz, Round = 1 };
    }

    private static ImaginedFight Fight(int[] blocked, params Combatant[] fighters)
    {
        return new ImaginedFight { Map = Open(blocked), Fighters = [.. fighters], ActorId = Hidanz, Round = 1 };
    }

    private static double ChanceAt(int cell, Combatant enemy, int[] spells)
    {
        var fight = Fight(Forgelance(cell, 7, 3), enemy);

        return KillTactics.JudgeOf(fight, Knowledge(fight, (enemy.Id, spells)), TacticWeights.Default).KillChance(fight);
    }

    [Fact]
    public void ACadobOmbKillsWithinItsWalkAndItsBlast()
    {
        // 1 MP and a circle of 2 about itself.
        var omb = Monster(-1, CadobOmb, Middle, 1400, 10, 1);

        Assert.Equal(1, ChanceAt(Off(3, 0), omb, [CadeauExplosif]));
        Assert.Equal(1, ChanceAt(Off(2, 1), omb, [CadeauExplosif]));
        Assert.Equal(0, ChanceAt(Off(4, 0), omb, [CadeauExplosif]));
    }

    [Fact]
    public void PapaNowelEatsWithinItsWalk()
    {
        var papa = Monster(-1, PapaNowel, Middle, 3900, 10, 2);

        Assert.Equal(1, ChanceAt(Off(0, 3), papa, [Infantophagie]));
        Assert.Equal(0, ChanceAt(Off(0, 4), papa, [Infantophagie]));
    }

    [Fact]
    public void APullBringsTheFighterWithinTheKill()
    {
        // Aligned, a walk of 2 and a pull of 3 bring a fighter 6 cells away beside it; one 7 away, or out of every line Papa
        // Nowel walks to, stays away.
        var papa = Monster(-1, PapaNowel, Middle, 3900, 10, 2);

        Assert.Equal(1, ChanceAt(Off(6, 0), papa, [Infantophagie, AspirNenfan]));
        Assert.Equal(0, ChanceAt(Off(7, 0), papa, [Infantophagie, AspirNenfan]));
        Assert.Equal(0, ChanceAt(Off(4, 3), papa, [Infantophagie, AspirNenfan]));
    }

    [Fact]
    public void APullBringsTheFighterWithinTheBlows()
    {
        // Surprise drainante strikes beside its caster, which stands still: only the pull brings the fighter there.
        var fight = Fight(Forgelance(Off(4, 0), 7, 3), Monster(-1, Cadob, Middle, 4500, 8, 0));
        var striking = KillTactics.JudgeOf(fight, Knowledge(fight, (-1, [SurpriseDrainante])), TacticWeights.Default);
        var pulling = KillTactics.JudgeOf(fight, Knowledge(fight, (-1, [SurpriseDrainante, AspirNenfan])), TacticWeights.Default);

        Assert.Equal(0, striking.Threat(fight, Hidanz));
        Assert.True(pulling.Threat(fight, Hidanz) > 0);
    }

    [Fact]
    public void TheCadobSummonsACadobOmbAThirdOfTheTime()
    {
        // Summoned beside the Cadob', the Cadob'Omb walks a cell and blows up in a circle of 2.
        var cadob = Monster(-1, Cadob, Middle, 4500, 11, 5);

        Assert.InRange(ChanceAt(Off(4, 0), cadob, [InvocationDeCadob]), 0.33, 0.34);
        Assert.Equal(0, ChanceAt(Off(5, 0), cadob, [InvocationDeCadob]));
    }

    [Fact]
    public void AKillOnlyItsCasterMaySelectThreatensNobody()
    {
        Assert.Equal(0, ChanceAt(Off(1, 0), Monster(-1, CadobOmb, Middle, 1400, 10, 1), [Sacrifice]));
    }

    [Fact]
    public void PlacementPrefersACellOutOfTheBlast()
    {
        var fight = Fight(Forgelance(Off(2, 0), 7, 5), Monster(-1, CadobOmb, Middle, 1400, 10, 1));
        var knowledge = Knowledge(fight, (Hidanz, [FerRouge]), (-1, [CadeauExplosif]));

        Assert.Equal(Off(4, 0), KillTactics.Place(fight, [Off(3, 0), Off(4, 0)], knowledge, TacticWeights.Default));
    }

    [Fact]
    public void AFirstTurnIsSearchedOnlyFromTheCellsOutOfTheBlast()
    {
        // D657 after D652: the character playing first, its own cell and the nearer one in the Cadob'Omb's walk and blast.
        var fight = Fight(Forgelance(Off(2, 0), 7, 5), Monster(-1, CadobOmb, Middle, 1400, 10, 1));
        var knowledge = Knowledge(fight, (Hidanz, [FerRouge]), (-1, [CadeauExplosif]));

        Assert.Equal([Off(4, 0)], KillTactics.FirstTurnCells(fight, [Off(3, 0), Off(4, 0)], knowledge, TacticWeights.Default, [Hidanz, -1]));
    }

    [Fact]
    public void NoFirstTurnIsSearchedWhenAnEnemyPlaysFirst()
    {
        // The enemy moves before the first turn: where the character stands is the threat's to judge (D478).
        var fight = Fight(Forgelance(Off(6, 0), 7, 5), Monster(-1, CadobOmb, Middle, 1400, 10, 1));
        var knowledge = Knowledge(fight, (Hidanz, [FerRouge]), (-1, [CadeauExplosif]));

        Assert.Empty(KillTactics.FirstTurnCells(fight, [Off(5, 0), Off(7, 0)], knowledge, TacticWeights.Default, [-1, Hidanz]));
        Assert.Empty(KillTactics.FirstTurnCells(fight, [Off(5, 0), Off(7, 0)], knowledge, TacticWeights.Default, []));
    }

    [Fact]
    public void WithNoSafeCellTheTurnEndsWhereAKillIsLeastLikely()
    {
        // Each Cadob' brings a Cadob'Omb a third of the time; between both, a cell either reaches is the likeliest end.
        var fight = Fight(
            [Off(4, 1), Off(4, -1)],
            Forgelance(Off(4, 0), 0, 1),
            Monster(-1, Cadob, Middle, 4500, 11, 5),
            Monster(-2, Cadob, Off(8, 0), 4500, 11, 5));
        var knowledge = Knowledge(fight, (-1, [InvocationDeCadob]), (-2, [InvocationDeCadob]));

        var plan = KillTactics.Plan(fight, knowledge, TacticWeights.Default, TurnSearchLimits.Default with { Clock = new TickingClock(TimeSpan.Zero) });

        Assert.Contains(End(fight, plan).Actor.Cell, new[] { Off(3, 0), Off(5, 0) });
        Assert.InRange(plan.KillChance, 0.33, 0.34);
    }

    [Fact]
    public void ACadobWhoseSummonsKillIsStruckFirst()
    {
        // Two monsters that hit alike, their grades' characteristics the same (D675), one out of Fer Rouge's reach of the other:
        // the one that summons Cadob'Ombs is struck.
        var fight = Fight(
            Forgelance(Middle, 3, 0),
            Monster(-1, Cadob, Off(5, 0), 4500, 11, 5),
            Monster(-2, 839, Off(-5, 0), 4500, 11, 5));
        var knowledge = Knowledge(fight, (Hidanz, [FerRouge]), (-1, [InvocationDeCadob, SurpriseDrainante, SurpriseEmpoisonnante]), (-2, [SurpriseDrainante, SurpriseEmpoisonnante]));

        var end = End(fight, KillTactics.Plan(fight, knowledge, TacticWeights.Default, TurnSearchLimits.Default with { Clock = new TickingClock(TimeSpan.Zero) }));

        Assert.True(end.Find(-1)!.Life < 4500);
        Assert.Equal(4500, end.Find(-2)!.Life);
    }
}
