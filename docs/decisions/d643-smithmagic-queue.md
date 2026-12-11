# The smithmagic queue (D643)

A part of [the decisions](README.md); each decision has one line in [the index](../decisions-index.md).

## D643: A character's smithmagic queue cycles through objects of its bags, one attempt each, until each is done, and an item keeps several named setups

*2026-12-05, outside the roadmap's steps, asked by the owner, who forges five Anneaux de Padgref at once and wants the bot to
try each in turn rather than one to its end. Refines D617, D620, D623 and D641.*

- **Several setups by item.** An item's file `studio/smithmagic/<itemId>.json` now holds `{ ItemId, Chosen, Setups[] }`,
  each setup with an `Id` (a GUID) and a `Name`, « Exo PA » beside « Exo PM ». `Chosen` is the one a run on the item reads
  and a queued object is given first: the last saved, chosen or picked. A file written before holds one setup: it is read as
  the item's first, given an id and named from its run (« Exo PA », « Standard »), and written again at once in the new
  shape, so that the id a queue names it by holds. A file that does not read is left as it is. Export (D620) writes one
  setup as before, with its id and name; import reads one written before or after as a new setup of its item, a fresh id and
  its name, or one made from its run, beside the item's others. The editor picks, makes (empty or a copy), renames and
  deletes them; « Réglages enregistrés » groups them under their item.
- **The queue.** Objects of the bags, by uid (D641 measured uids stable through the workshop and restocks), each with one
  setup of its item, by its id, in the player's order. Kept by character as `studio/smithmagic/queues/<account>-<character>.json`
  (`SmithmagicQueues`): its entries, each Waiting, Done or Missing, the object it is at, and whether it was paused. Written
  aside then moved, as the setups are; read again after a restart, the run goes on from the object it was at. No database
  table: the queue is the player's plan, as the setups are; the measured totals stay in `SmithmagicItems` (D641).
- **The cycle.** A run of a character whose queue holds an object not done plays the queue. It takes the queue's object to
  the workshop, the one there taken back to the bags first (`ExchangeObjectMoveRequest`, quantity -1), the workshop left
  open, and makes one attempt with the object's setup: an exo setup brings the lines to their targets, then passes one exo
  rune; the exo taken, the object is done, else the cycle goes on to the next object waiting. A standard setup's attempt is
  its whole run: the object is done at its end. Past the queue's end the cycle starts again from its first object waiting,
  until none is: the run ends « QueueDone ». A, B and C on exo setups are tried A, B, C, A, B, C…, each one dropped once its
  exo took.
- **Missing objects.** An object neither the bags nor the workshop holds is passed, marked Missing, and noted in the journal
  (« … n'est ni dans l'inventaire ni dans l'atelier : la file continue sans lui »). A queue started again looks for its
  missing objects again.
- **Budgets and stops** are each object's: each has its own session, its budgets, counts and exo tries, kept while the run
  cycles. A budget reached, a drop or a rune out with restock off stops the whole queue, as it stops a run, its cycle kept
  where it was. Each rune still adds to its object's totals by uid (D641), its exo run counted once across the cycle.
- **Start, pause, stop.** Start plays the queue from the object it was at. Pause stops the run and keeps that object; stop
  stops it and starts the next time from the first object waiting. The objects done stay done until removed, or the queue
  emptied after a question. A profile's Smithmagic state plays the character's queue when it holds an object not done, the
  single-item run otherwise.
- **Shown** in the character's « File d'attente » view, beside « Atelier » and « Carte »: the forgeable objects of the bags
  as cards, searched and filtered by type, each opening the game's tooltip (picture, name, « Niveau N · Type », its set in
  yellow, its effects in green), queued with a setup of its item or given one first (« Créer un réglage »); the queue's rows,
  each object's setup, its lines at target, exo tries and kamas, and its status, the one forged now lit, moved by drag or
  arrows. A setup edited from the queue opens in the workshop's editor with a way back.
- **Pack.** The item cards' set names come from a new optional entry, `items/sets` (`ItemSetCatalog`), the sets and their
  items; the pack format stays 17, and a pack without the entry shows no set.
- **Not measured.** Taking an object out of the open workshop with quantity -1 is the client's way read from its code, not
  seen in a capture; should the server not answer, the walk to the workshop leaves it and opens it again (D623).
- **Rejected.** A queue in the database: it is a plan the player edits, not a measure. One setup per object rather than per
  item: setups are shared by every object of an item, and an object picks one. Cycling within a standard setup: a standard
  run aims at its lines, which one rune each in turn would only slow.
