# Smithmagic's restock by lots, and runs started from a saved setup (D596)

A part of [the decisions](README.md); each decision has one line in [the index](../decisions-index.md).

## D596: A restock goes once a rune is out, buys one lot of its own size of each rune of the setup that is out in one trip with the prices, and a saved setup starts a run anywhere, the item taken to the nearest workshop for it

*2026-11-30, outside the roadmap's steps, the owner's asks after his game test of D594 and D595. Supersedes D594's quantity,
reorder point and lot choice, and D595's price trip before a run when a restock is due; builds D590, D593, D594, D595; leans on
D29, D79, D83.*

- **What the game test showed.** On the bot's capture of 2026-11-30 (`20261130-092257`, client 3.7.14.18), a restock meant to
  bring a rune to 100 bought lots of 1 one after the other, about once a second, each an `ObjectQuantityEvent` on the same stack:
  `RestockLots` chose the lot of 1 because it was the cheapest by the one (143, against 1,783 the ten and 16,779 the hundred),
  then bought as many as the quantity needed. The marketplace was opened three times in a minute: the price trip before the
  run, then the restock, each going there and coming back.
- **What a purchase is, measured.** On the player's capture of 2026-11-29 (`20261129-212527`, lots of 1 then 10) and the bot's,
  `MarketBuyRequest`'s first field is the lot's size, 1, 10 or 100, and its fifth the lot's price, the offer's price at that
  size: a lot of 100 is one request for 100 runes at the hundred's price (98,781 on the bot's capture, the offer then listing
  1,977, 10,868, 98,781 and 980,000).
- **A restock only at 0.** The run restocks only when DofusFM chose a rune no stack holds (`StrategyPause.MissingRune`); a rune
  with one left is passed. D594's reorder point (a fifth of the quantity) is gone with the quantity.
- **One lot of its own size, every rune out, one trip.** A setup's restock names a lot by rune (`RestockSetup.Lots`), 1, 10 or
  100, 10 when it names none (`LotOf`). When a restock is due, the runes it buys are settled before it leaves: the rune lacking,
  then each rune of the setup (`SmithmagicSetup.RunesOf`, the exo's included) none of which is left (`RestockTrip.Out`). At the
  marketplace each is bought once, one lot of its own size, never split into smaller lots nor bought twice
  (`MarketBuying.BuyAsync`, listed again just before); then the setup's other prices are read, and the trip comes back once.
  Caps, the spending limit and the kamas budget are D594's.
- **The automatic cap.** It reads the price known before the trip plus the margin. A rune of no price ever known is listed
  first at the marketplace, and capped by the price of its lot just listed plus the margin: the purchase then goes through
  unless the price rose by more than the margin between the listing and the purchase. A fixed cap applies as it is; a rune
  lacking with no fixed cap is not worth the trip (`RestockEnd.NoPrice`, nothing sent).
- **No price trip before a restock.** On the first step of a run on an item, when a restock is due then, the restock's trip
  reads the setup's prices and the price trip of D595 is not made: one trip, not two.
- **Migration.** A setup saved with D594's `Quantity` reads with its other fields as they were and every rune by the default lot:
  System.Text.Json leaves the unknown property out. The studio saves a lot only when it is not the default.
- **The forgemagus skills, measured.** In 3.7.14.18's `SkillsDataRoot`, six skills have `isForgemagus` set, each on the item
  types of its `modifiableItemTypeIds`: 113 (weapons: types 5, 6, 7, 8, 19, 22, 271), 118 (bows, wands, staffs: 2, 3, 4), 164
  (belts, boots: 10, 11), 166 (hats, cloaks: 16, 17), 168 (amulets, rings: 1, 9), 351 (shields: 82); no type has two. The pack
  keeps them in an entry of its own, `jobs/forgemagus` (`ForgemagusCatalog`), written by `scripts/extract.cs`; the format stays
  16, and a pack without the entry reads as before, a start from a saved setup then refused with « update the game data ».
- **The workshops, measured.** The client's hints draw the smithmagic workshops with picture 308 (« Atelier des forgemages »),
  on seven maps; through the world graph each has one inside behind a door (skill 184) at its coordinates (`WorldInsides`,
  D79): 54530069, 91750921, 149946368, 163055618, 211288064, 213647360 and 217056262. The captures of 2026-11-29 opened
  217056262 (behind 212601859, which also holds a runes' marketplace): its four elements are interactive 117, 521410 offering
  113, 118 and 351, 521411 offering 166, 521412 offering 164, 523832 offering 168. The six others were never seen.
- **Start from a saved setup.** Each saved setup of the workspace has a Start button, enabled while the character is idle
  (connected, not fighting, not taken over, no activity, behavior or price trip), its tooltip saying why not otherwise. It takes
  the item in the workshop if it is that item, else the first of the bags by its id, not worn, saying which when there are
  several; none refuses with a toast, the bank never searched. The run (`SmithmagicStart`, `WorkshopJourney`) finds the item's
  skill, then a workshop: on its own map if one offers the skill, else the nearest of the workshops' maps by the world graph,
  zaaps as banking allows; it leaves a dialog it is in, travels, uses the element offering the skill, puts the item in
  (`WorkshopEntry`, shared with the trips' return) and forges as any run. Already in a workshop with the item, it starts at once.
  Every failure ends the run with its reason (`WorkshopEnd`, `SmithmagicEnd.Workshop`), never a second try.
- **The studio.** The restock section lists every rune of the setup with its lot (a 1 / 10 / 100 segment) and, at a fixed price,
  its cap; the quantity is gone. The run's panel shows « To the workshop » and « Putting the item in » during the walk, and a
  restock's purchases by rune (« Rune 1/3 »).
- **Not measured in game**: the purchases by the lot, the merged trip and the walk to a workshop are tested on the fake game and
  seen in headless drawings only. Six of the seven workshops were never entered; that each holds the six skills is assumed from
  the one measured.
- **Rejected.**
  - Keeping a quantity and choosing the cheapest lots to reach it: it bought a hundred lots of 1 in game, slow and loud.
  - A reorder point: the owner wants a rune bought only once it is out.
  - The six skills in code, as `RuneMarketplaces` keeps its ids: the client's table says which skill works on which type, and a
    new type or skill comes with the next extraction rather than a code change.
  - A pack format 17: an entry added to format 16 leaves the packs already published readable, the start from a saved setup
    alone needing the new one.
  - Fetching the item from the bank: the owner asked for none.
