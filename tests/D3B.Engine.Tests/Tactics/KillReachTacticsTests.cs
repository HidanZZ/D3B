using D3B.Data.Maps;
using D3B.Engine.Fights;
using D3B.Engine.Tactics;
using static D3B.Engine.Tests.Fights.TestFights;
using static D3B.Engine.Tests.Tactics.KillReachFights;

namespace D3B.Engine.Tests.Tactics;

/// <summary>
/// The kills outright the judge fears where a turn ends (D652): cast from where the enemy walks, after a pull, by a summon it
/// brings; and the blows an enemy readies with a self-buff, a dash or a teleport (D676).
/// </summary>
public sealed class KillReachTacticsTests
{
    // The cells of map 66196742, where the owner lost on 2026-12-11 (D676): those walked on, and the walls that block the
    // sight; the sight crosses every other cell.
    private static readonly int[] _floe =
    [
        90, 92, 103, 104, 105, 106, 117, 118, 119, 120, 121, 130, 131, 132, 133, 134, 135, 144, 145, 146, 147, 148, 149, 150, 157, 158, 159, 160, 161,
        162, 163, 164, 171, 172, 173, 174, 175, 177, 178, 179, 184, 185, 186, 187, 188, 191, 192, 193, 198, 199, 200, 201, 202, 203, 205, 206, 207, 208,
        211, 212, 213, 214, 216, 217, 218, 219, 220, 221, 222, 225, 226, 227, 230, 231, 232, 233, 234, 235, 236, 239, 240, 241, 242, 244, 245, 246, 247,
        248, 249, 254, 255, 256, 257, 260, 261, 262, 263, 264, 268, 269, 270, 271, 273, 274, 275, 277, 278, 282, 283, 284, 285, 286, 287, 288, 289, 291,
        292, 295, 296, 297, 298, 299, 300, 301, 302, 303, 305, 310, 311, 313, 314, 315, 317, 319, 324, 325, 327, 328, 329, 330, 331, 332, 333, 338, 339,
        341, 342, 343, 344, 345, 347, 348, 351, 352, 354, 356, 357, 358, 360, 361, 362, 365, 366, 368, 371, 372, 373, 375, 376, 379, 380, 381, 382, 384,
        385, 386, 387, 388, 389, 394, 395, 396, 397, 398, 399, 400, 401, 402, 403, 407, 408, 409, 410, 411, 412, 413, 414, 415, 416, 417, 421, 422, 423,
        424, 425, 426, 428, 429, 430, 431, 432, 435, 436, 437, 439, 440, 442, 443, 444, 445, 450, 451, 452, 453, 454, 456, 457, 458, 459, 464, 465, 466,
        467, 469, 470, 471, 472, 479, 480, 481, 482, 483, 484, 486, 493, 494, 495, 496, 497, 508, 509, 510, 511, 522, 524,
    ];

    private static readonly int[] _walls = [215, 229, 243, 258, 259, 272, 276, 304, 318, 326, 340, 346, 353, 359, 367, 374, 427, 438, 441];

    private static readonly int[] _glutin = [Boolkiroul, NamasPamouss, Ebouledeneigement];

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

    private static double ThreatAt(int cell, Combatant enemy, int[] spells)
    {
        var fight = Fight(Forgelance(cell, 7, 3), enemy);

        return KillTactics.JudgeOf(fight, Knowledge(fight, (enemy.Id, spells)), TacticWeights.Default).Threat(fight, Hidanz, null);
    }

    // The fight of 2026-12-11 as the Forgelance's second turn began, the Forgelance and the Abominable yiti on the cells given.
    private static ImaginedFight Floe(int forgelance, int yiti, int actionPoints, int movementPoints)
    {
        var cells = new MapCell[MapData.CellCount];

        for (var cell = 0; cell < cells.Length; cell++)
            cells[cell] = new MapCell(MapCellProperties.LineOfSight, 0, 0, 0, 0, 1 << 4, 0);

        foreach (var cell in _floe)
            cells[cell] = new MapCell(MapCellProperties.Walkable | MapCellProperties.LineOfSight, 0, 0, 0, 0, 1 << 4, 0);

        foreach (var cell in _walls)
            cells[cell] = new MapCell(MapCellProperties.None, 0, 0, 0, 0, 1 << 4, 0);

        return new ImaginedFight
        {
            Map = new FightMap(66196742, cells),
            Fighters =
            [
                Forgelance(forgelance, actionPoints, movementPoints) with { Life = 2680, MaxLife = 3641 },
                Monster(-1, 869, 186, 3515, 11, 5),
                Monster(-2, Glutin, 257, 3031, 11, 6),
                Monster(-3, 839, yiti, 4699, 11, 5),
                Monster(-4, Cadob, 158, 4400, 11, 5),
                Monster(-7, CadobImbo, 145, 1400, 10, 4, -4),
            ],
            ActorId = Hidanz,
            Round = 2,
        };
    }

    [Fact]
    public void ADashBringsTheGlutinWithinItsBlows()
    {
        // A walk of 6 leaves it 5 cells away in line, in Boolkiroul's range: its dash of 4 brings it beside the fighter, where
        // Namas'Pamouss strikes on top of Boolkiroul.
        var glutin = Monster(-1, Glutin, Off(11, 0), 3975, 11, 6);

        Assert.Equal(0, ThreatAt(Middle, glutin, [NamasPamouss]));
        Assert.True(ThreatAt(Middle, glutin, [Boolkiroul, NamasPamouss]) > ThreatAt(Middle, glutin, [Boolkiroul]));
    }

    [Fact]
    public void ASelfBuffBringsTheGlutinTwoCellsFurther()
    {
        // Ebouledeneigement's 2 MP, then the walk, the dash and the blow: 2 + 3 + 4 of its 11 AP.
        var glutin = Monster(-1, Glutin, Off(13, 0), 3975, 11, 6);

        Assert.Equal(0, ThreatAt(Middle, glutin, [Boolkiroul, NamasPamouss]));
        Assert.True(ThreatAt(Middle, glutin, _glutin) > 0);
    }

    [Fact]
    public void ATeleportBringsTheEnemyBesideTheFighter()
    {
        // Infantophagie kills beside its caster, which walks no cell here: only Vajra's teleport brings it there.
        var papa = Monster(-1, PapaNowel, Off(4, 0), 3900, 10, 0);

        Assert.Equal(0, ChanceAt(Middle, papa, [Infantophagie]));
        Assert.Equal(1, ChanceAt(Middle, papa, [Vajra, Infantophagie]));
    }

    [Fact]
    public void TheGlutinThreatensTheCellWhereItStruckTheOwner()
    {
        // The second turn ended on 159, the Glutin 7 cells away: it took 2 MP, walked, dashed with Boolkiroul and struck 647.
        var fight = Floe(159, 173, 0, 0);
        var judge = KillTactics.JudgeOf(fight, Knowledge(fight, (-2, _glutin)), TacticWeights.Default);

        Assert.True(judge.Threat(fight, Hidanz, null) > 0);
    }

    [Fact]
    public void TheSecondTurnEndsOutOfTheReadiedGlutinsReach()
    {
        // With 8 AP and 1 MP, Maelstrom swaps the Forgelance onto the Cadob'Imbo's cell, the one cell it reaches out of the
        // Glutin's buff, walk and dash; blind to them, the turn ended where it stood.
        var fight = Floe(173, 159, 8, 1);
        var knowledge = Knowledge(fight, (Hidanz, [FerRouge, Maelstrom]), (-1, [PicDeGlace]), (-2, _glutin));

        var end = End(fight, KillTactics.Plan(fight, knowledge, TacticWeights.Default, TurnSearchLimits.Default with { Clock = new TickingClock(TimeSpan.Zero) }));
        var glutin = KillTactics.JudgeOf(end, Knowledge(end, (-2, _glutin)), TacticWeights.Default);

        Assert.Equal(145, end.Actor.Cell);
        Assert.Equal(0, glutin.Threat(end, Hidanz, null));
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
