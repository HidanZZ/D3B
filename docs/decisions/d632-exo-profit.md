# The exo profit (D632)

A part of [the decisions](README.md); each decision has one line in [the index](../decisions-index.md).

## D632: The marketplace's equipment listings are read object by object, and the craft page's « Exos » tab and the smithmagic workspace say for each item and exo or overmage the cheapest object with it, what making it costs and the margin, the chance an exo rune takes 1 % until the player's runs measure it

*2026-12-02, outside the roadmap's steps, asked by the owner: which exos and overmages are worth making against what the
marketplace sells them for. Builds on D617, D621, D622, D624, D625, D627, D628, D629, D630, D631.*

- **Read.** An equipment's `MarketItemPricesEvent` gives each object its effects: `MarketOffer.item_type = 4` and
  `repeated ObjectEffect effects = 5`, the inventory's `ObjectEffect`, measured on the owner's 15 captures of 3.7.14.18
  (3,502 equipment offers of 161 items, 1,459 with an exo) and pinned, mapping format 32. Only the effects of a number are kept,
  a date's or a weapon's damage being other fields of the oneof. `MarketPrices.Listing` keeps each object of an effect at its
  cheapest price of one (`ItemListing`, `ListedObject`, `ListedEffect`); the observer records it into `ItemListings`
  (`IItemListings`) for the items of the equipment's marketplaces only, by server and item, the latest replacing the item's.
  The raw objects are kept, not their reading: the base's least roll is the player's, so a listing is read again as it changes.
- **Reading.** `ExoListing` reads a listing against the item's natural lines (`SmithmagicTables.RangesOf`), the effects signed
  by `SmithmagicTables.SignedEffects` (a `-` effect a malus). An exo is a characteristic of `ExoTarget` (PA, PM, PO, Invo, %
  spell damage) above 0 that the item has no line of, or only a malus; an overmage a value above its line's top. An object's
  roll is the mean of its lines' places between their bounds, clamped, the lines of one value left out. The cheapest object with
  a stat sells it; the base is the cheapest of no exo, without the stat, rolled at least the least asked (80 % by default).
- **The cost.** `ExoQuote`: cost = B + N × (P + R), N = 1 / p tries, B the base, P the stat's normal rune, R the weight an exo
  rune takes back, its weight at the cheapest price per weight of the item's lines' runes, rounded up; the margin is the
  cheapest with the stat less the cost, and over the cost. The marketplace's tax is not counted, and every tooltip says so.
  An overmage is reckoned the same with its line's normal rune.
- **The chance.** 1 % by default (`ExoRate.DefaultChance`), the craft page's « Chance d'exo % » setting it for every item and a
  setup's own (`SmithmagicSetup.ExoChance`, `ExoMinimumRoll`) for its item. Once the player's smithmagic runs passed an exo rune
  of an item and stat, their rate stands over both, said « basé sur N essais »: successes over tries, and with none taken
  p = min(default, 1 / (tries + 1)), so that a run of failures lowers it without reaching 0. An overmage keeps the default:
  a run adds an exo, never an overmage.
- **The runs.** `SmithmagicActivity` records each exo run (`ExoRun`, `ExoRuns`): the item, the stat, its exo runes, the
  kamas the session spent since the item's first rune and whether the exo took, one record a run and item replaced as it goes.
- **Kept.** `Listings` (`ListingRecorder`: the objects as `uid:price:effect=value,…;…`) and `ExoRuns` (`ExoRunRecorder`)
  in D3B's database, migration `ExoListings`, read back before the host starts.
- **The workspace.** An exo setup's header says beside the craft « Exo PA : HDV … · coût … · marge … (…) · base ≥ 80 % ·
  il y a … », its tooltip the breakdown; « jamais relevé à l'HDV » before the item's first listing. The exo's line takes the
  setup's own chance and roll, empty for the page's.
- **The « Exos » tab.** The craft page's third tab ranks every item a smith forges (`ForgemagusCatalog`) of lines: a row an
  item and an exo it can take and each overmage its listing shows, with its level, type, cheapest with it, base, cost, margin,
  margin % and sales over 30 days, sortable by any column, the rows lacking a figure last; filtered by type, level, stat (each
  exo, « Overmage »), the base's least roll and the chance, the 150 first drawn, the rows in sight only (D630). An item never
  listed has no row: it is counted and its trips fetch it first (D628, D631). The filters are kept in `app.json`
  (`AppPreferences.ExoRanking`).
- **Rejected.** Keeping only each listing's reading: a new least roll would need the marketplace read again. An overmage's
  rate measured: the activity never aims at one. A chance of 0 after failures only: one unlucky run would make an exo free.
  Counting the tax: its rate was never measured on this server. Weighing R with the rune's chance to take: the weight lost a
  failure was never measured, so R counts the rune's whole weight each try.
