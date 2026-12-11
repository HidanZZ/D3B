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
