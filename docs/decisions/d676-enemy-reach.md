# The enemies' reach: self-buffs, dashes, teleports and MP taken (D676)

A part of [the decisions](README.md); each decision has one line in [the index](../decisions-index.md). The kills outright
are [D652](d652-kill-reach.md); the fighters' characteristics [D675](d675-fighter-characteristics.md).

## D676: An enemy's threat counts its self-buffs, its dashes and teleports toward a fighter, and the MP it takes from the fighter playing

*2026-12-11, after LostFight's report: the owner's character lost a « noel zone 180 » fight on map 66060548. Builds on D652,
D270 and D675.*

- **Found.** Fight of 2026-12-11 20:23, replayed from the capture, its fight map 66196742:
  - Round 2: the character on 173, 8 AP and 1 MP, 2,680 life of 3,641. The Glutin malfaisant (monster 843) on 257, 7 cells
    away, 11 AP and 6 MP.
  - The Glutin cast Ebouledeneigement (836, effect 128, +2 MP to itself), walked, dashed with Boolkiroul (851, effect
    1042, toward the target, and −2 AP), and struck with 852 (−2 MP) for 647.
  - The plan of that turn ended on 159, the Glutin's threat 0: `FightJudge.Threaten` and `KillReach` counted the walk,
    pulls and summons, and no self-buff, dash, teleport, nor the MP taken.
- **Made**, from the pack's effects only, no monster named:
  - `KillReach.Moves` gives where an enemy may stand ready to strike a fighter, with the AP and MP it has left:
    - after its self-buffs that raise its MP, AP or range (`EffectKind.Boost` on those characteristics, landing on the
      caster), alone or together, as many as its AP allows (at most 4 combinations);
    - then, from each cell it walks to: a pull of the fighter (D652), a dash to it (`CasterPulled`, 1042), or a teleport
      (`Teleport`, 4) to a free cell beside it.
  - `FightJudge.Threaten` and `KillReach` both strike from those fights, so the threat and the kill chance include them.
  - A spell that takes AP or MP from its target (`EffectKind.Deboost` on characteristic 1 or 23, `JudgeTurns.Drains`) is
    counted where it lands on the fighter playing (`JudgeTables.Drained`). Its next turn is weighed with those points
    removed (`NextTurnPoints`, the approach), and the threat on it grows by `FrozenStrikesAgain` (0.5) times the share of
    its MP taken, because the enemies strike a frozen fighter again (`FightJudge.Freeze`).
  - Another fighter's buffs on the fighter playing now count in its next turn's points until that fighter plays.
- **Tested.** Five tests on the floe map, from the pack's levels of 836, 851, 852, 879 and 23747 (`KillReachTacticsTests`):
  the dash, the self-buff two cells farther, a teleport beside the fighter, the threat on 159, and the second turn ending
  out of the readied Glutin's reach. All fail without the change; the tests of D652 stay green.
- **Replayed**, the lost fight: round 1 ends on 175 (on 213 before), round 2 on 145, the Glutin's threat 0 there and a kill
  chance of 0.33 from the Cadob'Omb, instead of 159 where the Glutin struck. On 159 the Glutin's threat is now 414 (0
  before).
- **Measured** on the noel 110 capture of 2026-12-11 (1,088 turns replayed with `--turns`, the search budget 0.8 s):
  - The threat foreseen: 147,503 before, 200,537 now, against 186,311 life lost; the sum was 21 % short and is 8 % over.
    The absolute error per turn grew from 226,595 to 255,937.
  - The plans are more prudent: damage planned 3,143,066 before, 2,924,047 now (−7 %); kills foreseen 734 against 640;
    the life the reply takes 244,719 against 222,693. Over two turns, 5,104,103 against 4,978,839 (−2.5 %).
  - Against the turns played: damage less 817 before, 842 now; kills fewer 309 before, 421 now.
  - The search time: halfway 840 ms before, 829 ms now; 90 % 881 ms and 863 ms. One search took 8.5 s once, its
    machine shared with other replays.
- **Rejected:**
  - A self-buff in the enemies' reply (`FightTactics.Reply`): replayed on the noel capture, the reply foresaw 1.9 times
    the blows the character took (1.4 before), and the lost fight's plans did not change without it.
  - Naming the Glutin or any monster: the pack's effects give each spell's kind.
- **Not measured:**
  - The weight `FrozenStrikesAgain` (0.5) has no test of its own and is not fitted on captures.
  - A self-buff the enemy holds already, with an interval longer than its duration (Patinage, 834: +3 MP for 2 turns,
    every 3 rounds), is counted again each round; the monsters' casts are not known to the imagined fight.
  - The search's beam drops the plan ending on 159 in round 2; that is the beam's width, not the threat.
