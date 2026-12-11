# The smithmagic overmage (D653)

A part of [the decisions](README.md); each decision has one line in [the index](../decisions-index.md). The setup is
[D617](d617-smithmagic.md) and its workspace [D620](d620-smithmagic-workspace.md), the exo runs and their records
[D632](d632-exo-profit.md), [D637](d637-smithmagic-fixes.md) and [D641](d637-smithmagic-fixes.md), the queue
[D643](d643-smithmagic-queue.md).

## D653: A setup's line may aim past its item's maximum, as far as the game's 101 of weight allows, and the run then tries that line's normal rune as an exo run tries its own

*2026-12-10, asked by the owner: Bottes Cycloïdes roll 3 to 5 % critical hits, and he wants 7. Builds on D617, D632, D637,
D641 and D643; refines D632's « an overmage keeps the default ».*

- **Found.** In game, 6 critical hits on these boots take often, 7 only on a critical success of the rune, about 1 % of
  the time, as an exo does. The owner's captures of 2026-12-09 on 3.8.2.5 (item 14093) agree: from 5 to 6, about 4 runes
  of 13 took; from 6 to 7, none of 10. A critical rune that failed with a reliquat of 10 or more took 10 of it and dropped
  no line. No line of these captures passed 101 of weight. The editor refused any target above the line's maximum.
- **The game's limit.** A line's weight is its value times its normal rune's weight per point (`RuneCatalog`: the rune's
  weight over its bonus; critical hits 10, vitality 0.2). The game refuses a rune that would take a line past its maximum
  to more than 101 of weight; a line whose maximum already weighs 101 or more has no overmage. With several lines past
  their maxima, each one's whole weight plus the part past their maxima of the others must stay within 101. Sources:
  [Dofus Fashionista's smithmagic guide](https://dofusfashionista.gg/fr/forgemagie) (the 101, the weights, a line 30 of
  weight past its roll taking only on a critical success, about 1 %), and the
  [official forum's thread of 2022](https://www.dofus.com/fr/forum/1067-artisanat-elevage/2377037-questions-forgemagie)
  for the sum across lines. `Overmage` holds the rule: `MostOf` the highest target a line may take beside the others,
  `Fits` whether a set of targets holds, `Allows` whether a rune on the item as it stands keeps within it.
- **The editor.** A line's target goes up to `MostOf`: 10 for the boots' critical hits. A target past the maximum shows
  an « Overmage » badge on its row. A higher one typed is brought down to the most, and the row says why under it
  (« 11 refusé : 10 au plus, la limite d'overmage du jeu … »). An exo setup keeps its lines within their maxima, since an
  exo and an overmage count against the same 101; the editor says so. The stop on a lost line is hidden for a setup with
  an overmage: a rune's failure past the maximum is the run's lot, as an exo's is. `SmithmagicSetup.Reconcile` brings a
  saved target down the same way; a setup saved before, its targets at most at their maxima, reads unchanged.
- **The run.** `LinePlans` gives an overmaged line the maximum as its floor and the target as `Overmage`. DofusFM brings
  every line to its floor first, as before, the overmaged line to its maximum, but then keeps the reliquat
  (`DofusFm.Choose(keepPool: true)`) rather than spending it on precision. `DofusFm.ChooseOvermage` then passes the line's
  normal rune, the smallest step, never past the target, the least reliquat lost on a failure. It pauses rather than pass
  a rune the 101 refuses, and asks for a restock as the exo does when the rune is short. A line knocked below its maximum
  is raised again by DofusFM before the next try. Several overmaged lines are tried in the item's order. The run ends with
  `SmithmagicEnd.OvermageReached`, « Overmage {0} obtenu après {1} runes », once the last reaches its target. In the queue,
  each try is the object's one attempt of the cycle, as an exo rune is.
- **Records.** Each try is counted as the exo's are, in the session's exo tries and kamas and in `ExoRuns` by item and
  characteristic, with no change to the file: an exo's characteristic is one the item has no line of, an overmage's one it
  has, so the two never mix. A run's success is the target reached. The exo profit now reads an overmage's rate from
  these records too, where D632 kept the default.
- **Rejected.**
  - Trying the overmage with a Pa or Ra rune: a larger step weighs more, passes the target, and loses more reliquat.
  - Letting a setup hold an exo and an overmage at once: the two share the 101, and the measured exo rate would be
    another one.
  - Refusing outright a target past the limit: the field would keep a value the run cannot reach.
- **Not verified.** The chance a rune takes past the maximum is the community's estimate, not measured on 3.8.2.5. The
  sum across lines comes from Dofus 2 (2022); no capture had two lines past their maxima. The captures' item 14093 is
  taken to be the Bottes Cycloïdes.
