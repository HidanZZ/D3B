# Crowded dungeon rooms (D633)

A part of [the decisions](README.md); each decision has one line in [the index](../decisions-index.md).

## D633: A room's group still shown that could not be attacked keeps the room unwon and is tried again a bounded number of times

*2026-12-03, outside the roadmap's steps, asked by the owner: the « dj noel » profile stopped in dungeon 36, the Christmas
dungeon, crowded with other players. Amends D525 and D522; builds on D89, D384, D518.*

- **Measured** on the owner's two captures of 3 December 2026 (13:21 to 15:20 and 15:44 to 16:35 UTC) and the day's journal.
  Dungeon 36's five rooms (66585088 to 66589184) each show one group, actor -20000. Another player attacking it, the server
  shows the group, removes it and shows it again in one millisecond, then removes the player: the group is never taken, the
  next attacker meets it again. 17 of D3B's walks to a room's group were left unconfirmed by the client or refused, most with
  such an attack during the walk. At 16:19:35.327 on map 66586112, five players on cell 425 and the group on 382, player
  6446055777 walked 425, 410, 382 one millisecond before D3B's `MapMovementRequest` on the same cells; the server showed D3B's
  walk, the group's show, removal and show came 907 ms later, and no `MapMovementConfirmRequest` followed. The character then
  stood on the group's cell, its walk held (D89), and its `AttackMonsterRequest` at 16:19:37.9 and 16:19:41.4 got no answer.
- **The fault.** `MapFight` gave up the group on a walk not confirmed, and attacked from a held walk without letting it go;
  D525 then took the room as won, a group standing in it. The character travelled to the rooms left, which only the server's
  move after a win joins: three journeys found no path and the run failed (« No room of dungeon 36 left to win can be walked
  to », 12 times that day), the restart ladder (D518) walking back to the same group. In the boss's room, every room taken as
  won, the exit was sought where no NPC stands (« No NPC of the last map of dungeon 36 let the character out », 5 of 6).
- **Made.** `MapFight` walks to a group whose walk is held as to one elsewhere, so that `WalkToAsync` lets the walk go by a step
  aside first (D89), and walks again after a walk not confirmed or refused, within its 3 walks to a group. In a room, a group of
  one to eight monsters still shown once `MapFight` began no fight keeps the room unwon: the journal gets a note (« Le groupe de
  la salle n'a pas pu être attaqué, pris par un autre joueur ou la marche vers lui sans réponse : attente de 5 s, puis nouvel
  essai (n/12) »), the step waits 5 s, or less if the map changes, and tries again; the 13th try fails the run (« The room's
  group could not be attacked, 12 times in a row. ») for the restart. A fight in the run, a restart or another room starts the
  count again. A room with no group left is still won and left on foot (D525). The fighting AI is not changed.
- **The other exit.** At 13:42:16 the exit NPC 795 on map 66590208 offered only reply 11563 « Prendre l'Étoile du Sapik et
  sortir. » (question 8685) instead of 8720 « Sortir. » (46 times in the captures); the extraction's rule (D522) missed it and
  the run failed (the 6th « No NPC of the last map »). The extraction keeps 11563 by id, beside the two measured exits; it counts
  once the 3.7.14.18 pack is extracted again, its format unchanged.
- **Left.** The door's failure of 13:51:02 is not the crowd's: the keeper offered only 11157 « Téléporter les membres du
  groupe. », the character's last key of item 12150 spent at 13:49:33 and the keyring's charge for the dungeon used, as D524
  foresees. The failure of 14:02:30 (« No way leads to the door ») came after the owner started the activity again on the exit
  map 66590208: a new activity knows no dungeon it is in and travels to the door. Neither is changed here.
- **Not measured**: the retries never ran in game; a crowded room may hold the character the whole 12 tries.
