# The kills outright the AI flees (D652)

A part of [the decisions](README.md); each decision has one line in [the index](../decisions-index.md). The judge's threat
is [D201](d176-d208-step-9.md) and [D208](d176-d208-step-9.md), the reply [D211](d209-d252-step-9.md), the summons
[D269](d253-d292-step-9.md) and [D270](d253-d292-step-9.md), the placement by the turn order
[D478](d478-placement-turn-order.md).

## D652: A spell that kills outright is deadly wherever it reaches next turn, after a walk, a pull or a summon

*2026-12-10, after the owner's report of 4 deaths at full life on the captures of 2026-12-03 to 2026-12-09. Builds on
D201, D208 and D270; refines D478.*

- **Found.** The character died 4 times in one blow, at 87 to 96 % of its life. Each time, its turn had ended where an enemy
  could kill it outright next turn. The threat counts life, so a blow that kills whatever the life left, effect 141, weighed
  nothing more than its damage, and none of these spells deals damage.
  - 2026-12-03 19:52 and 2026-12-07 20:16, map 66850820: Papa Nowel (872) walked 2 cells, once also pulled the character 3
    cells with Aspir'nenfan (882), then cast Infantophagie (2792, range 1).
  - 2026-12-03 23:39, map 66196740: a Cadob'Omb (888) cast Cadeau explosif (893, a circle of 2 about itself) at once.
  - 2026-12-09 22:29, map 66324484: the Cadob' (906) summoned a Cadob'Omb beside the character with Invocation de Cadob'
    (24803, a third of the time), and the Cadob'Omb blew up as its first turn began.
  - In 2 of the deaths, the Forgelance's Vajra (23829), not Fer Rouge, teleported it there.
- **Made.** `KillReach`, which `FightJudge` owns, gives the chance the enemies kill a fighter of the side playing outright
  before it plays again. It is built from the pack's effects, with no monster named:
  - A kill is an immediate effect (trigger `I`, no delay) of kind `Kill`: 141, and now also 405, 2796 and 4023.
  - It reaches the fighter from every cell the enemy walks to with its MP, tackle counted, on every cell its range and
    `CastRules.Check` allow whose zone holds the fighter. A range-0 zone about the caster counts too. The mask decides:
    a sure selection counts in full, an unknown one half, a random effect by its chance.
  - A pull (kind `Pull`) cast from a cell the enemy walks to moves the fighter as `Imagination` moves it. The enemy then
    strikes from there with the AP and MP it has left. The pull extends the damage threat the same way.
  - An enemy summon spell places its summon on each free cell its range allows from where the summoner stands. The summon
    plays right after its summoner, so its kill and its damage count at once, weighed by its chance.
  - At a chance of `FightJudge.LethalChance` (0.2) or more on the protected fighter, an end costs 10⁷ times the chance,
    more than any fight is worth. So the search ends its turn there only when no end it found is safe, and then where the
    chance is lowest. The cost applies to every judged node and to the finalists after the reply, so a teleport's landing
    cell counts as a walk's end does. The placement judges each cell the same way.
  - For another ally, the chance counts as its whole life lost; below the bar, as that share of its life.
  - An enemy whose kill can select the protected fighter, or whose summons can, is a priority target. Each point of its
    life weighs 0.4 more times its menace, and its being alive weighs 1.5 times its menace times the protected fighter's
    most life. The deadly cost still comes first.
  - `TurnPlan.KillChance` gives the chance where the plan ends. The bot logs a warning when a plan or a placement ends at
    the bar or above.
- **Measured.** 4 replay tests in `OneShotDeathTests` set the fighters on the cells the server gave, on an open map. Each
  fails on 34ae5053 and passes now. On the captures, replayed with `scripts/fights.cs --turns`, the search unbudgeted:
  - The 2026-12-09 capture: 29 turns, 18 changed. 9 ends were deadly before, 0 now. The damage planned per won fight went
    from 12,952 to 12,778 (−1.3 %), 4 fights won of 5 both times.
  - 8 captures of 2026-12-04 to 2026-12-07, the 20:16 death among them: 268 turns, 2 changed, 3,474 planned per won fight
    both times. 1 end was deadly before and after: a companion's turn, which cannot move the character it protects.
  - Search time, median and 90th percentile: 651 and 1,392 ms before, 737 and 1,389 ms now on the 2026-12-09 capture;
    642 and 1,134 ms before, 667 and 1,151 ms now on the 8 others.
- **Rejected:** a kill weighed as damage equal to the life left, because a fighter at full life then still ends at the
  enemy's reach when the fight gains more there; a kill imagined in the enemies' reply, because the reply tries only a few
  cells for each enemy and none of the deaths' walks or pulls; the likeliest summon alone, as the reply brings it, because
  a third is above the bar and the Cadob'Omb is not the likeliest; hard-coding Papa Nowel's and the Cadob'Omb's spells.
