# The placement cells on client 3.8.2.5 (D651)

A part of [the decisions](README.md); each decision has one line in [the index](../decisions-index.md). The placement cells
are [D125](d110-d125-step-5.md) and [D180](d176-d208-step-9.md), the readable protocol's 3.8.2.5 numbers
[D607](d606-migration-3-8-data.md) and [D613](d613-fight-guessed-fields.md), the mapping's formats [D45](d034-d063-step-3.md).

## D651: Client 3.8.2.5 sends the challengers' placement cells first, so the readable protocol swaps the two lists' numbers

*2026-12-09, after the owner's capture of 2026-12-09 on 3.8.2.5, where D3B asked for a cell the server refused. Refines
D607 and D180.*

- **Seen.** In the last fight of the capture, fight 3230 on map 66324484, D3B asked for cell 482 and the server left the
  character on 233. 482 was in the monsters' list.
- **Measured** (a throwaway reader that prints counts and the cells of one fight). On 3.8.2.5, in each of the capture's 5
  fights, the character read as a challenger, team value 0, both in its fighter and in the placement's event. It started
  on the first list of `PlacementCells` in all 5 fights, the 27 monsters on the second. The 2 requests the server
  answered by moving the character were for cells of the first list. D3B's 2 requests were for cells of the second
  list, and the server refused both. On 3.7.14.18, read with the release `client-3.7.14.18`'s mapping 28, the character,
  team value 0 too, started on the second list in each of 3,671 fights, the monsters on the first. The server accepted
  2,064 requests there.
- **Why.** The team value and its enum did not change: 0 is the attacking character's team in both builds, and the
  monsters' team is the other one. The schemas have the same two packed `int32` lists on fields 1 and 2. 3.8.2.5 only
  swaps which list is which, one of the fields D607 kept from 3.7 that the client's code could not settle.
- **Made.** `PlacementCells.challenger_cells` is field 1 and `defender_cells` field 2. `FightState.OwnCells` picks the
  list by team, as before, and gives the server's list for the character. A test in `FightEventsTests` builds fight 3230's
  cells from the wire numbers and fails on the old ones. The mapping's contract is unchanged, since the digest ignores
  field names, so the mapping stays at format 35. Rebuilt with the capture, it pairs both fields as before.
- **Known debt.** The placement cells the bots learned on 3.8.2.5 before this fix (D275) have the two teams swapped.
  They are kept as separate rows of `FightPlacements`.
- **Upstream.** `AerafalDev/D3B`'s `main`, at ab3ffc0f, has the same numbers and so the same bug on 3.8.2.5.
- **Rejected:** reading the character's team the other way, because the team value is 0 in both builds and the
  monsters' is the other one, so the swap is in the cells; adding a field pin to the mapping, because D3B does not
  translate renumbered fields (D607), and the readable `.proto` carries 3.8.2.5's numbers.
