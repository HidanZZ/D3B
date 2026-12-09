# The data and prices of crafting and farming (D622)

A part of [the decisions](README.md); each decision has one line in [the index](../decisions-index.md).

## D622: The pack adds the recipes, the monsters' drops and the sub-areas' monsters, a price trip goes through the nearest marketplace of each kind a list of items needs and comes back once, each lot's price is kept, and every fight's loot is recorded

*2026-11-30, outside the roadmap's steps, the owner's ask for a craft's cost and a farming profit page (D623). Builds D617,
D619, D620, D621; leans on D10, D145, D275.*

- **What the client holds.** Measured on client 3.7.14.18 with a throwaway reader of the tables, never committed:
  `RecipesDataRoot` keys each recipe by the item crafted (`resultId`), with `jobId`, `resultLevel`, `ingredientIds` and
  `quantities` paired; 4,743 recipes of 15 jobs, 24,591 ingredients, none naming an item the items' table lacks. A monster's
  `drops` give `objectId`, `percentDropForGrade1` to `5`, `count`, `criterions` and `hasCriterions`; there is no prospection
  threshold any more (the field a threshold had is absent), so the pack keeps 0. 13,567 drops of 2,348 monsters, 3,513 items,
  8,645 of them under a criterion. `count` is 63 for 12,916 drops, 1 for 641, 2 and 100 for four each: kept as is, its
  meaning not measured. Monsters of more than five grades, such as monster 64 of eight, are given the fifth grade's chance above it.
  `globalDrops` and `temporisDrops` are events' and left out.
- **What the pack adds.** Three entries beside the others, the format staying 17 as D618 and D621 did: `recipes/catalog`,
  `monsters/drops`, and `monsters/subareas`, the sub-areas' own monsters (those the atlas keeps and a hunt reads) found both
  ways, 444 sub-areas and 1,681 monsters; the 266 pairs only the monsters' own `subareas` name, events' and quests', stay out
  as the atlas leaves them. A pack written before them reads, and each of `GameTables.Recipes`, `MonsterDrops` and
  `SubAreaMonsters` throws `KeyNotFoundException`, which the pages say as "update the game data".
- **Every kind of marketplace.** The hints of category 2 draw seven kinds, each its own picture, and the interactives name
  each its own element: resources (226, 313, 9 maps), equipment (227, 314, 8), consumables (228, 315, 8), runes (220, 318, 5),
  creatures (218, 319, 7), souls (217, 320, 2) and cosmetics (229, 381, 6). The client holds no table of the types each sells
  (`AuctionHousesDataRoot` holds 7 rows of an id, a type and the lots only): the server names them as the marketplace opens.
  The owner's captures of 2026-11-29 and 2026-11-30 opened three, read with a decoder never committed printing ids only: the
  runes' 8 types, the resources' 68, the equipment's 31 (weapons, the Dofus, trophies, companions and the tax collectors'
  items among them), kept as measured in `Marketplaces`. The four never opened are guessed from the items' super-types:
  consumables 6 and 70, creatures 12, cosmetics 22 and 25, souls the full soul stones (85) and the guardians' and
  archmonsters' souls (327, 328). Skill 355 is taken to open every kind to buy, measured on the runes' only.
- **One trip for any items.** `IItemPriceTrips` groups the items by the kind that sells their type, then makes one
  `MarketTrip` of a stop a kind: each time to the nearest marketplace of a kind not yet visited, the zaaps allowed as the bank's
  journey allows them, so that the stops come in the order of the shortest next step; at each, every price asked one request at
  a time with the bot's delays, the items of a type the marketplace did not open with left out, then left; back once to where it
  started, the workshop's item put back in. It goes only when the bot is idle, refusing with a text in the app's language; a
  marketplace not opening or closing, or a journey failing, ends it where it stands, as D620's trip does.
- **Each lot's price.** `IItemLotPrices` gives, beside D617's price of one, the cheapest offer of each lot size the last listing
  showed, the whole lot's price, sizes nobody sells left out; kept with the item's price, of the same server and the same
  listing, in a column of the prices' table. A fresher price recorded without its lots leaves none rather than older ones.
- **Every fight's loot.** At each fight's end, a bot records its map, the enemy team's monsters (their summons aside), the items
  and quantities the character won, the fight's duration from its start, and the character's own prospecting (48): the team's
  is not in what the end tells. `ILootHistory` gives a character's fights oldest first; D3B's database keeps them, read back
  before the host starts.
- **Rejected.** Reading the types of the four kinds never opened from the server at each opening and learning them: the guess
  is checked at every opening anyway, and a list learned once would need its own storage. Taking the monsters' own
  `subareas` for the sub-areas' monsters: they add monsters of events, which a farm should not plan on. Throwing an older
  pack's format away for three entries: an additive entry keeps every older pack readable.
