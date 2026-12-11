# The fighters' characteristics at the placement (D675)

A part of [the decisions](README.md); each decision has one line in [the index](../decisions-index.md). The characteristics out
of fights are [D263](d253-d292-step-9.md); a summon's from its grade [D269](d253-d292-step-9.md); the kills outright
[D652](d652-kill-reach.md); the fights' speed [D657](d656-merge-main-1-5-3.md).

## D675: The character's characteristics out of fights and a monster's grade complete the fighters where the fight leaves them out

*2026-12-11, after FightSpeed's report that the character's damage is imagined without its characteristics (D657). Builds on
D193, D263, D269 and D652.*

- **Found.** Replayed on the 2 captures of 2026-12-11 (about 1,100 fights, 3.8.4.8):
  - The server shows every fighter before the fight starts (`FightFighterShowEvent`) with its life, AP, MP and resistances,
    and no strength, chance, agility, intelligence, power or elements' damage, in all of them.
  - As the fight starts, `FightSynchronizeEvent` gives every fighter all its characteristics, and `FightEvents` keeps them. So
    every turn the character played already held them (3,024 of 3,024 turn starts). The gap is the placement only.
  - At that start, the character's characteristics equal those the server gives it out of fights, all 21 the formulas read
    in all 1,066 fights. A monster's equal its grade's in the pack, 27 grades of 27. Its lock is a tenth of its agility plus
    its grade's, as a summon's is (9f2).
  - At the placement, `FightPlay` judges the fight's odds once and places the character. Without the characteristics, 1,143
    fights of 1,145 were judged risky (turns to win 35.7 against 21.5 to lose, on average), so `TacticWeights.Prudent`
    played them, and no challenge (D198, D466).
- **Made.**
  - `GradeCharacteristics` gives a grade's characteristics by the ids the formulas read. `Summons` and `GroupJudge` use it,
    so that a summon, a monster of the fight and a monster of a judged group are made one way.
  - `FightCombatants.Of` completes a monster that is no summon with its grade's characteristics, where the fight gave none.
    A summon's come with it as it is summoned.
  - `ImaginedFights` completes the character with its characteristics out of fights (`CharacterState.Characteristics`), where
    the fight gave none. What the fight gave stays the fight's: life, AP, MP, resistances, buffs, and all of them once the
    fight starts.
  - An allied player or a companion stays as the server shows it: nothing else is known of it before the fight starts.
  - The fixtures of D652 give each monster its grade's primary characteristics and power, from the 3.8.4.8 pack. The four
    deaths are avoided as before. One test needed two monsters that hit alike: its second monster is now one whose grade
    equals the Cadob's.
- **Measured** with the fighters as the placement shows them, each cast of the captures imagined again and compared with the
  life the server announced; mean error of a cast, normal hits:
  - The character, first round: 87 % before (89,686 imagined against 827,934 dealt), 5.9 % now (854,856). As the fight's own
    characteristics give it: 5.9 %. Later rounds: 68 % before, 4.4 % now.
  - The monsters, first round: 77 % before (62,233 imagined against 195,747), 14 % now (272,694). As the fight's own give it:
    6.7 % (201,964). The rest is the buffs cast before the monsters play, such as a power of −185 against its grade's 15.
  - Critical hits: 86 % before, 8.2 % now, first round, the character. Later rounds stay at 36 %, also in the fight's own:
    that is the crits and buffs of D207, apart from this.
- **The behaviour.**
  - The odds: 0 fights of 1,145 judged risky now; turns to win 2.7, to lose 4.6, on average. The fights are played with
    `TacticWeights.Default` or `Group` and their challenges, as D198 meant, no longer `Prudent`.
  - The placement: `FightTactics.Place`, every threat and the default weights, chooses another cell in 323 fights of 1,145.
    The placement bench's damage of the first turn from the chosen cell went from 242,779 to 2,318,982.
  - The turns: replayed with `--turns`, the search unbudgeted, 1,707 turns before and 1,710 now, the damage planned
    3,454 a turn both times and the blows in the best element 2,741 and 2,743. The turns did not change: they already held
    the characteristics.
  - The element and the spell at the placement's first turn (D657) and the kill-reach's damage at the placement now use the
    real scales.
- **Rejected:** taking every characteristic from out of fights, because the fight's own hold the buffs and the fight's
  modifiers; giving a summon its grade's alone, because a summon's are raised by its summoner (D269); guessing an allied
  player's from its level, because nothing measured supports it.
