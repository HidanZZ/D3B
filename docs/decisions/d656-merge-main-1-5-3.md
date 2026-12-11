# Main's 1.5.3 merged into the smithmagic branch (D656)

A part of [the decisions](README.md); each decision has one line in [the index](../decisions-index.md). Main's client
3.8.4.8 and 1.5.3 are [D615 and D616](d615-client-3-8-4-8.md); the last merge [D648](d648-merge-main-1-5-2.md); the
fork's 3.8.3.7 [D654 and D655](d654-client-3-8-3-7.md).

## D656: Main's 1.5.3 merged, the branch's decisions after main's as D617 to D655, and the fork on client 3.8.4.8 with its own pins

*2026-12-11, outside the roadmap's steps, asked by the owner: `upstream/main` (D615 and D616, the app's 1.5.3, client
3.8.4.8) merged into `feature/smithmagic`, both keeping what they do. Builds on D33, D45, D615, D636, D648 and D655.*

- **The numbers.** Main keeps D615 and D616. The branch's own, D615 to D653 as D648 and the decisions after it left them,
  are D617 to D655 in the same order, two more, in their files, anchors, the index, the code's comments, the tests and the
  texts' comments; D636 and D648 still say the numbers the branch had before them; its commits keep the numbers they
  were written with.
- **The conflicts.** The client's version, in `ClientVersion`, the bug report's placeholder and `docs/development.md`:
  main's 3.8.4.8. The index and the decisions' list: main's group, then the branch's. `client.md`: the branch's 3.8.3.7,
  then 3.8.4.8, main's measurements with the branch's (below). `status.md`: the branch's, with main's two decisions.
- **The pins.** Main's `Pins/3.8.4.8.json` is its 3.8.2.5's, 235 messages, without the 19 messages and 2 enums the
  branch re-pinned (D648, D649). The branch's file is `Pins/3.8.3.7.json`, its version changed: 254 messages
  and 2 enums.
- **Measured.** `scripts/schema.cs` writes for 3.8.4.8 the bytes of 3.8.2.5's and 3.8.3.7's schema, 172,773 bytes,
  SHA-256 `8b9c2f99…`. The mapping, format 35, made with `--without-captures`: 296 messages, 597 fields, 33 enums and 198
  values, no failure, 18,415 bytes, as 3.8.3.7's (D655). The pack, format 18, by the branch's extractor: 118,466,900
  bytes, each count client.md gives for 3.8.3.7 but the world graph's ([client.md](../client.md#client-3848)).
- **The world graph.** Ankama made 3.8.4.8's graph again: 11,496 vertices, 31,292 edges, 31,739 transitions and 659
  criteria, against 3.8.3.7's stale 11,498, 31,295, 31,741 and 660. Every vertex's zone is walkable on its map and every
  door's element is on it: `WorldExtractor.Reconcile` (D654) renumbers, drops and changes nothing, and the client's graph
  is the pack's. The reconcile stays, for a build that ships maps again without its graph.
- **Made.** `ClientVersion` is 3.8.4.8, so the app's next build embeds the build's files (D172). Main's release
  `client-3.8.4.8` holds pack 17 and mapping 31, which the branch does not read: its `data-18.pack`, `schema-1.binpb` and
  `mapping-35.binpb` are written on the development machine and not published. 3.8.2.5 and 3.8.3.7 keep their pins, and
  a host on either still reads its own files.
- **Left open.** No capture of 3.8.4.8 was taken: the guesses of 3.8.2.5 stay guesses (D655). Which elements the new graph's
  doors of La Source name, against those D654 dropped, is not compared beyond the counts.
- **Rejected.**
  - Keeping the branch's numbers and renumbering main's: main's are published.
  - Main's pins for 3.8.4.8: without the branch's, its marketplace, smithmagic and dungeon exit messages pair by structure
    alone, a pairing no capture or code reading measured.
  - A mapping format change: the readable protocol and the schema are unchanged.

## D657: The fight's searches run inside its pace, a placement on its cell paced once, and the first turn's placement switchable

*2026-12-11, outside the roadmap's steps, asked by the owner: dungeon fights as fast as a player, no faster, at no added
risk. Builds on D202, D478, D479, D508, D590 and D652.*

- **Measured.** On the owner's capture of 2026-12-11, 13:55–16:41 UTC (368 fights of « dj noel 110 »), the client's last
  acknowledgement to the AI's next cast took 0.420 s (median 0.419), its next walk 0.365 s: the 0.3 s pace and, before
  it, the search. Replayed on the same capture in Release, 3,892 searches took 131 ms on average (median 112, p90 225,
  102 over 0.3 s), 10.5 a fight. A placement left on the server's cell, 57 % of them, waited two paces before its
  readiness: one before a move it did not send, one before the readiness.
- **The pace from the last action.** Each action's pace runs from the moment the AI took up the turn again, the client's
  acknowledgement of the last, or the turn's start for the first, the search inside it: an action waits the longest of
  the pace and its search, not their sum. Every request still comes 0.3 s at least after the last action the client
  showed. Estimated 1.36 s a fight on the replayed search times.
- **The placement.** Its pace runs from the AI's last request, the search inside it. A character left on its cell sends no
  move and waits no pace for it: the readiness is its next action, one pace after the last. `Fights:ReadyAtOnce` (D590)
  leaves the pace out only after a move. 0.3 s in each placement without a move.
- **The first turn's placement.** `FightTactics.FirstTurnCells` gives, for a character no enemy plays before, its own
  cell and its free ones where a kill outright stays under a fifth (D652), at most 12; each cell's first turn is
  searched as a turn is (`TurnSearchLimits.Placement`, 300 ms), on the AI's threads at once, and
  `FightTactics.ByFirstTurn` moves the character only for a turn worth 1 % more than its own cell's. Replayed on the 368
  placements: 9.75 cells, 286 ms on six threads (p90 361), the planned first turn's damage 4.5 % higher than from the
  judge's cell. The fights whose cell it chose took more rounds in three rooms of four (room 1 2.89 against 2.72, room 3
  3.00 against 2.87, room 4 2.39 against 2.03; room 2 2.10 against 2.38): the search's damage left out the character's
  characteristics. Replayed again with them counted: 389 ms on six threads (p90 498), a move in 327 placements of 368,
  and the first turn played out from its cell, searched again after each action, dealt 3,232 and killed 0.32 monsters,
  against 3,392 and 0.51 from the cell the owner's fights started on: the plan's worth weighs the enemies' reply, not
  the turn's damage alone. `FightConduct.PlacesByFirstTurn`, no setting, is off; to be turned on only for a bench showing
  fewer rounds.
- **Rejected.**
  - `Fights:ReadyAtOnce` on for the owner: after a move, it sends the readiness 30 to 60 ms after the server's answer,
    under the 0.3 s between two actions the owner keeps.
  - A pace under 0.3 s: the owner keeps the player's pace (D479).
  - A kill order over two turns: on the same capture, the damage the AI's own blows spent past a kill in its first two
    turns would have ended at most 28 of the 183 fights of three rounds: 0.5 s a fight at best, were every point of it
    moved to the survivors.
  - The keeper's replies at once: their 0.5 s is the client's drawing of each question (D77), 1 s a run.
