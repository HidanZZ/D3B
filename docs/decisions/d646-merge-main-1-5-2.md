# Main's 1.5.2 merged into the smithmagic branch (D646)

A part of [the decisions](README.md); each decision has one line in [the index](../decisions-index.md). Main's migration to
client 3.8.2.5 is [D606](d606-migration-3-8-data.md) to [D609](d608-migration-3-8-gameplay.md), its mappings of 3.8.2.5
[D611](d611-harvest-use-end.md) and [D613](d613-fight-guessed-fields.md); the last merge [D634](d634-merge-main-1-4-0.md).

## D646: Main's 1.5.2 merged, the branch's decisions after main's as D615 to D645, mapping format 34 and pack format 18

*2026-12-09, outside the roadmap's steps, asked by the owner: `upstream/main` (D603 to D614, the app's 1.5.0 to 1.5.2, client
3.8.2.5) merged into `feature/smithmagic`, both keeping what they do. Builds on D25, D33, D45, D607 and D634.*

- **The numbers.** Main keeps D603 to D614. The branch's own, D603 to D633 as D634 left them, are D615 to D645 in the same
  order, twelve more, in their files, anchors, the index, the code's comments, the tests and the texts' comments; D634 still
  says D590 to D608 for the numbers the branch first wrote; its commits keep the numbers they were written with.
- **The mapping.** Main published formats 29 to 31 for 3.8.2.5; the branch's 32 and 33 were contracts of 3.7.14.18, never
  published. The merged contract is format 34, `mapping-34.binpb`: main's 31 and the branch's messages and fields.
- **The pack.** Main published `data-17.pack` with the Relative zones and the breeds' lineages (D606, D608); the branch's 17
  (D634) added its entries to main's 16. Both 17s are different packs under one name, which D33 forbids: the merged pack is
  format 18, main's 17 with the branch's entries (`items/effects`, `items/sets`, `icons/characteristics`, `jobs/forgemagus`,
  `recipes/catalog`, `monsters/drops`, `monsters/subareas`).
- **The texts.** A dungeon's text keeps the branch's crowded rooms and leave button with main's keeper's stories (D603); the
  inventory's `ObjectItem` keeps main's `uid` (field 4 of 3.8.2.5) and the branch's `effects`.
- **The map's id.** 3.8.2.5 sends a map's id in `MapInformationRequest` as an `int32`, no more an `int64`: the branch's tests
  that build one cast it.
- **The drops.** 3.8.2.5 gives a monster's drop its chances as one list of doubles, `percentDropsForGrades`, where
  3.7.14.18 gave five floats, `percentDropForGrade1` to `5`: `extract.cs` reads the list, a grade past its end taking its
  last chance, as the fifth did; the Unity reader reads a vector of doubles. 13,899 drops of 2,379 monsters, against
  13,567 of 2,348.
- **Rejected.**
  - Keeping the branch's numbers and renumbering main's: main's are published, in its releases and its players' reports.
  - Format 32 for the merged mapping, as the branch's own: the branch's 32 and 33 read 3.7.14.18 and stay on the
    development machine that wrote them, and one number names one contract.
  - Pack format 17 for the merged pack: main's `data-17.pack` is published.
