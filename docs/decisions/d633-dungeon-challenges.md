# A dungeon profile's challenges (D633)

A part of [the decisions](README.md); each decision has one line in [the index](../decisions-index.md). The challenges read
are in [D461](d461-fights-challenges-read.md), the easy ones in [D466](d466-fights-challenges-easy.md) and
[D497](d497-fights-challenges-more.md).

## D633: A dungeon profile may try the simple challenges, the hunts' easy ones, left once the character's life falls under 40 %

*2026-12-07, outside the roadmap's steps, asked by the owner for the dungeon profile « dj noel » (dungeon 36): « Tenter les
défis simples », off by default. Builds D461, D466, D497, D520.*

- **Measured** on the owner's 28 game connections of 3.7.14.18 from 2 to 7 December, through mapping 33 and a throwaway
  reader printing names, challenge ids, counts and times only ([client-game.md](../client-game.md#the-game-the-challenges)):
  of 3,679 fights, 3,658 in a dungeon's room, 3,657 named two challenges of category 1, by two `ChallengeAddEvent` and a
  `ChallengeListEvent`, each with its `ChallengeResultEvent` before the fight's end; the boss's fight added the dungeon's
  own, of category 3, at a bonus of 0. No `ChallengeProposalRequest`, `ChallengeProposalEvent` or `ChallengeSelectionRequest`
  in any. Every message was already in mapping 33 (D461): no pin, the mapping and the pack formats unchanged.
- **The set**: the 23 criteria the AI already keeps (`TurnChallenge.Of`, `ChallengePlay.Easy`): Zombie, Statue, Nomade,
  Versatile, Collant, Misanthrope, Prudent, Raser les murs, De la même lignée, La diagonale du plein, En ligne de mire, Pas vu
  pas pris (the turn's MP, spells and end cell, D466), Hardi, Élémentaire, Sans-cœur, Premier, Dernier, Élitiste, Tueur à
  gages, Tueur à vue, Cruel, Ordonné and Focus (the blows and the kills, D497). Each constrains the turn's search, and the
  plan that keeps it wins only while its loss stays within three quarters of b / (1 + b) of the best's gain; the engine's
  tests hold each. 21 of them came up in the dungeon fights captured.
- **Made.** `DungeonSettings.Challenges`, a flag of the « What » section, off by default so a profile stored before reads
  it off; on, `DungeonActivity.Challenges` is `ChallengePlay.Easy`, and a follower plays for its master's as before (D446).
  `FightEnd` and the journal's `FightEndEntry` count the challenges the server said won and lost, the app's journal line
  says them, and the dungeon card counts them when the option is on.
- **Safety.** Besides D466's risky fight, a turn that would play for a challenge while the character holds less than 40 % of
  its life leaves every challenge for the fight (`FightPlay.IsEndangered`): logged, and noted once in the journal. It holds
  for every profile that plays challenges, the hunts' and the harvests' too.
- **Replayed** on 4 captures of 6 and 7 December (`scripts/fights.cs --turns`, main's code): of 72 turns played with a
  challenge, 31 kept by the best plan, 32 by the search, 9 left as too costly; a search keeping one took 884 ms halfway and
  1,830 ms at most, the machine shared.
- **Not made: choosing among proposals.** D461 measured the request, the two proposals and the selection in 5 fights of
  November, captures no longer on the machine, and none of December's holds one; with two challenges a dungeon fight now,
  what a selection replaces is not measured. To measure it: in a dungeon fight's placement, with D3B recording, ask the
  challenges' panel for proposals and choose one, in two or three fights.
- **Not measured**: a dungeon fight in game playing for its challenges; the AI plays for the first undecided one of the two
  it keeps, not both at once.
- **Rejected.**
  - A smaller list for the dungeons: the 23 are the owner's (D466, D497), each priced, and a second list a second convention.
  - Barbare and its bosses' versions (`Ma=1`): the weapon alone gives up most of a class's damage, 0 of 199 won.
  - Intouchable, Survivant and Contamination: they ask of what the enemies do, which no plan of the turn controls.
  - Partage, Chacun son monstre, Duel: they ask of every ally's kills or blows, which the character's turn alone cannot keep.
  - Deux pour le prix d'un, Blitzkrieg, Conquérant, Doume, J'en ai fait un pin's, Miroir, Imprévisible: they ask for kills
    in a given turn, place or order that a turn cannot always make, their rules not measured; 0 of 265 J'en ai fait un pin's
    and 0 of 246 Miroir won.
  - Chrono, Duo and the bosses' other own: a fight's length or group, and a bonus of 0.
  - Économe and Les petits d'abord: not met in the dungeon fights captured.
  - An HP share from the profile: the regeneration's share (`LifeShare`) says where a fight starts, not where it is lost.
