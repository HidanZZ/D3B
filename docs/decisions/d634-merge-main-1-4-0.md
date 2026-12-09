# Main's 1.4.0 merged into the smithmagic branch (D634)

A part of [the decisions](README.md); each decision has one line in [the index](../decisions-index.md). Main's fight conduct
is [D590](d590-fight-conduct.md) and [D596](d596-fight-conduct-settings.md), the branch's fight options
[D632](d632-fight-options-party.md); main's rooms attacked again [D598](d598-dungeon-boss-room.md), the branch's crowded rooms
[D631](d631-crowded-dungeon-rooms.md).

## D634: Main's 1.4.0 merged, the branch's decisions after main's as D615 to D633, one group of four fight settings, mapping format 32 and pack format 17

*2026-12-03, outside the roadmap's steps, asked by the owner: `upstream/main` (D590 to D602, the app's 1.3.0 and 1.4.0) merged
into `feature/smithmagic`, both keeping what they do. Refines D590, D596, D598, D631 and D632; builds on D25, D33, D45.*

- **The numbers.** Main keeps D590 to D602. The branch's own, D590 to D608 as it wrote them, are D615 to D633 in the same
  order, thirteen more, in their files, anchors, the index, the code's comments, the tests and the texts' comments; its
  commits keep the numbers they were written with.
- **One group of fight settings.** Settings, Bots, « Combats » holds four boxes, all every bot's, applied from each bot's next
  fight, all in `FightConduct` (`Bots.Conduct`, read as the placement starts, D596), `FightPreferences` gone:

  | Box | Key | Default | Was |
  | --- | --- | --- | --- |
  | « Fermer le combat aux autres joueurs » | `Fights:Close` | on | the branch's, D632 |
  | « Laisser les spectateurs regarder les combats » | `Fights:Spectators` | off | main's, D590; it replaces the branch's « Bloquer les spectateurs » (`Fights:RefuseSpectators`), on by default, as its opposite |
  | « Laisser rejoindre les membres du groupe » | `Fights:OpenToParty` | on | the branch's, D632 |
  | « Prête dès son placement fait » | `Fights:ReadyAtOnce` | off | main's, D590 |

  Main's spectators' box covers the branch's: off, both refuse spectators; the branch's off left option 0 alone, main's on
  opens a fight the server kept refusing them (D471), which a player letting spectators in wants. `Fights:RefuseSpectators`
  is read no more: an `app.json` holding `False` for it is to say `Fights:Spectators` `True` instead. A box writes its own key
  alone in `app.json`, as D596 made them. The options the AI sets (`FightPlay.OptionsOf`): a follower in its master's fight
  none; a master with followers, or a character alone to D3B in an in-game party with another member while `Fights:OpenToParty`
  is on, opens the fight, the latter turning `PartyOnly` on (D632); any other closes it when `Fights:Close` is on; then
  spectators refused unless `Fights:Spectators` is on.
- **A room's group.** The branch's crowded rooms (D631) take the place of main's three attacks again (D598): a group still
  standing that a fight lets through, no fight begun, keeps any room unwon, tried again every 5 s, 12 times, a note in the
  journal each, the run then failing (« The room's group could not be attacked, 12 times in a row »), where main's took the
  room as won after three tries 2 s apart, and failed the run only in the last room. Main's held walk let go of before each
  attack stays, beside the branch's walk again in `MapFight`; main's exit found by its NPC after a restart stays, as do the
  equipment kept (D592), the dungeon's keys and the items the branch's boss skip leaves with (D633) both kept out of the bank.
  Main's `FailNoAttack` text gives way to the branch's, which says the tries.
- **The mapping.** Main's format 28 holds the follower's join by its master's fight (D594); the branch's 28 to 31 were never
  published. The merged contract is format 32, `mapping-32.binpb`, holding main's 28 and the branch's four; 29 to 31 are left
  unrecorded, no mapping of them ever written for the merged line.
- **The pack.** Main published `data-16.pack` with more keepers' replies (D600), the layout of 15; the branch's 16 added
  `items/effects` (D615). Both 16s are different packs under one name, which D33 forbids: the merged pack is format 17, the
  branch's layout with main's replies and the branch's entries (`items/effects`, `icons/characteristics`, `jobs/forgemagus`,
  `recipes/catalog`, `monsters/drops`, `monsters/subareas`). The keepers' extraction keeps main's wordings and the branch's
  exit reply 11563 (D631).
- **Rejected.**
  - Both spectators' boxes: two settings saying the same, one the other's opposite.
  - The branch's box, `Fights:RefuseSpectators`, rather than main's: main's is published in 1.3.0 and set by its players.
  - Main's three tries 2 s apart for a room's group: measured too short in a crowded dungeon (D631).
  - Keeping the branch's numbers and renumbering main's: main's are published, in its releases and its players' reports.
