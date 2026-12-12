# A shield's worth (D685)

A part of [the decisions](README.md); each decision has one line in [the index](../decisions-index.md). The judge's comfort
is [D407](d407-d408-step-9-the-players-reports.md); the replied search [D210](d209-d252-step-9.md); the kills outright [D652](d652-kill-reach.md);
the fighters' characteristics [D675](d675-fighter-characteristics.md).

## D685: An ally's shield is worth the life it keeps the enemies' threat from taking, never life of itself

*2026-12-11, the owner's report: « the bot shields itself or heals when hitting would finish the fight faster ». Refines
D407 and D210.*

- **Found.** Replayed on the Forgelance's (level 206) captures of 2026-12-11: « noel 110 » (dungeon 37, 13:55–16:41, 370
  fights, 946 turns) and the Nowel zone (20:07–20:24, 25 fights, 82 turns). Each turn was played again as the bot plays it,
  replanned after each action, and again without the character's defensive spells (Phalange, Éclipse, Poinçon,
  Chevalerie). A cast is wasted when the turn without them ends the fight a round earlier, or when the character's life,
  less what its shields took, never falls under half; harmful when the round it lost also cost the character life.
  - As played, the AI on `TacticWeights.Prudent` before D675: 69 turns with a defensive cast in noel 110 (60 wasted, 8
    harmful, 1 useful, at 100 % life on average), 7 rounds lost; 20 turns in the zone (13 wasted, 6 harmful, 1 useful),
    8 rounds lost, 2.9 s a fight.
  - At D675, with the default weights, it was worse: 163 turns in noel 110 (153 wasted, 10 harmful, none useful), 22 rounds
    lost; 17 in the zone (12 wasted, 4 harmful, 1 useful), 6 rounds lost. D675 did not remove the cause.
  - The cause: the judge counted a shield as life. At full life a Phalange of 618 above the character's 3,769 raised its
    worth before the reply, so that the search's width went to the shielding plans and the blows that killed the last
    enemy were never weighed against the reply. On the zone's fight 2, round 2, the plan that killed it scored 11,007 once
    replied against 10,842 for the shield, and the search kept the shield. What the reply left of the shield also counted
    as life, past the fight's end.
- **Made.**
  - `FightJudge` counts an ally's life without its shield: in `Standing` and in the judge before the reply. The threat
    strikes the shield first: the shield is worth the life it keeps the enemies from taking, weighed by the life curve and
    the weights, and the death it keeps away. Once the enemies replied, what is left of it is worth nothing.
  - `AlliesWorth`, an enemy's view in the reply, still counts the shield, so that an enemy strikes a shielded fighter.
  - The weights and the odds are unchanged: the cause holds with every weights.
- **Measured** after, the same replays:
  - Noel 110: 11 turns with a defensive cast (8 wasted, 3 harmful), 3 rounds lost; the turns that end the fight 328 to 365
    of 370; the damage planned +0.8 %.
  - The zone: 2 turns (Éclipse, 1 useful, 1 wasted), no round lost; the turns that end the fight 22 to 28 of 25 fights; the
    damage planned +4 %. Its later fights (21:08–22:30, 16 fights): 9 turns to 4, 2 rounds lost to 0.
  - A search lasts as long: 465 ms a plan before, 468 after, on the zone's turns.
  - The kills outright (D652) and the four fights of `OneShotDeathTests` are avoided as before.
- **Rejected:**
  - A finish bonus for the plan that kills the last enemy: the replied search already prefers it, once the shield no longer
    crowds it out of the search.
  - Prudent weights chosen less often: at D675 noel 110 has no risky fight, and the shields came with the default weights.
  - A shield's leftover weighed over the rounds the odds foresee: the search's horizon ends after the next turn, and the
    enemies' blows after it are not counted either.
