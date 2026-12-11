# Main's 1.5.2 merged into the smithmagic branch (D648)

A part of [the decisions](README.md); each decision has one line in [the index](../decisions-index.md). Main's migration to
client 3.8.2.5 is [D606](d606-migration-3-8-data.md) to [D609](d608-migration-3-8-gameplay.md), its mappings of 3.8.2.5
[D611](d611-harvest-use-end.md) and [D613](d613-fight-guessed-fields.md); the last merge [D636](d636-merge-main-1-4-0.md).

## D648: Main's 1.5.2 merged, the branch's decisions after main's as D617 to D647, mapping format 34 and pack format 18

*2026-12-09, outside the roadmap's steps, asked by the owner: `upstream/main` (D603 to D614, the app's 1.5.0 to 1.5.2, client
3.8.2.5) merged into `feature/smithmagic`, both keeping what they do. Builds on D25, D33, D45, D607 and D636.*

- **The numbers.** Main keeps D603 to D614. The branch's own, D603 to D633 as D636 left them, are D617 to D647 in the same
  order, twelve more, in their files, anchors, the index, the code's comments, the tests and the texts' comments; D636 still
  says D590 to D608 for the numbers the branch first wrote; its commits keep the numbers they were written with.
- **The mapping.** Main published formats 29 to 31 for 3.8.2.5; the branch's 32 and 33 were contracts of 3.7.14.18, never
  published. The merged contract is format 34, `mapping-34.binpb`: main's 31 and the branch's messages and fields.
- **The pack.** Main published `data-17.pack` with the Relative zones and the breeds' lineages (D606, D608); the branch's 17
  (D636) added its entries to main's 16. Both 17s are different packs under one name, which D33 forbids: the merged pack is
  format 18, main's 17 with the branch's entries (`items/effects`, `items/sets`, `icons/characteristics`, `jobs/forgemagus`,
  `recipes/catalog`, `monsters/drops`, `monsters/subareas`).
- **The texts.** A dungeon's text keeps the branch's crowded rooms and leave button with main's keeper's stories (D603); the
  inventory's `ObjectItem` keeps main's `uid` (field 4 of 3.8.2.5) and the branch's `effects`.
- **The protocol.** The branch's messages carry 3.8.2.5's numbers, as main's do (D607), and are pinned in `3.8.2.5.json`.
  No capture of 3.8.2.5 holds them: each pair and number was read off 3.8.2.5's client code against 3.7.14.18's, whose
  numbers the captures measured. The obfuscator names classes, methods and fields in their declaration order, so a class
  of handlers or builders keeps its methods in the same order in both builds; each method reads or writes the message's
  fields in the same order, which gives each field's new number. Main's pins confirm the method: 31 of its 32 messages.
  - Smithmagic: `WorkshopStartedEvent` `kha`, its skill field 3; `SmithmagicResultEvent` `kgr`, its result 3 and its
    details 2; `SmithmagicDetails` `kgr.kgp`, its item 1, its change 2 and its pool 4. The result's checks compare the same
    values, so the enums keep their values. `ExchangeObjectUseInWorkshopRequest` `kim`: the builder writes the uid on 1,
    true on 2, 1 on 5 and the command's flag on 4. `ExchangeObjectRemovedEvent` `kgh`, its uid 2;
    `ExchangeObjectsAddedEvent`, the pool 1 and the objects 4, the only float and the only list of its kind.
  - Objects: `ObjectItem`'s effects are field 2; `ObjectEffect` `lpq`, its action 8 and its integer 2, the field from
    which the client builds the same `EffectInstanceInteger`.
  - Marketplaces: `MarketDescriptor` `kez`, its types 3 and its lots 9; `MarketItemPricesRequest` `kin`, 1 and 2;
    `MarketOffer` `kjo.kjm`, its uid 1, its prices 2, its effects 4 and its item 5; `MarketBuyRequest` `keu`, its uid 1,
    its price 2 and its quantity 3, its three unmeasured fields gone; `MarketOfferUpdatedEvent` `kfh`, its item 3 and its
    type 5; `MarketItemHistoryEvent` `ivo`, its days 2 and its hours 3, a third series, field 1, new; `MarketSales`
    `ivo.ivm`, its quantity 1, its average 2 and its time 4. By elimination, the one field of the kind left: the offer's
    type 3, the updated offer's uid 4, the sales' item 3, the workshop request's `number_3`.
  - `DungeonExitRequest` is `kkv`, which has no field in 3.8.2.5.
  - Not measured: `MarketItemPricesEvent` `kjo` holds the item and its type in fields 1 and 3, and
    `MarketBuyResultEvent` `kfd` the offer's uid in 1 or 3; the client reads none of them. D3B reads an answer's item and
    type off its offers, and takes either field for the item of an answer of no offer and for the offer of a purchase's
    result.
- **The map's id.** 3.8.2.5 sends a map's id in `MapInformationRequest` as an `int32`, no more an `int64`: the branch's tests
  that build one cast it.
- **The drops.** 3.8.2.5 gives a monster's drop its chances as one list of doubles, `percentDropsForGrades`, where
  3.7.14.18 gave five floats, `percentDropForGrade1` to `5`: `extract.cs` reads the list, a grade past its end taking its
  last chance, as the fifth did; the Unity reader reads a vector of doubles. 13,899 drops of 2,379 monsters, against
  13,567 of 2,348.
- **Rejected.**
  - Naming the two fields of the prices' answer and of the purchase's result: no code of 3.8.2.5 reads them, and no
    capture measures them; a wrong guess would leave every price trip and purchase waiting out its delay.
  - Keeping the branch's numbers and renumbering main's: main's are published, in its releases and its players' reports.
  - Format 32 for the merged mapping, as the branch's own: the branch's 32 and 33 read 3.7.14.18 and stay on the
    development machine that wrote them, and one number names one contract.
  - Pack format 17 for the merged pack: main's `data-17.pack` is published.

## D649: The branch's messages measured on 3.8.2.5, the prices answer's item 3 and type 1, the purchase result's offer 1

*2026-12-09, after D648, asked by the owner, who recorded a capture of 3.8.2.5 while D3B ran ccd0e34d. Refines D648;
builds on D617, D619, D621, D627, D645.*

- **Found.** The owner's capture of 2026-12-09, client 3.8.2.5, 3 minutes: a smithmagic workshop opened (skill 168), 10
  runes applied, 11 results, failures and successes, the pool gained, kept and lost, the item taken out; the runes'
  marketplace opened, 43 price requests and 30 answers, three lots bought; the dungeon left once.
- **Confirmed.** Every number D648 read off the client's code holds on the wire: `WorkshopStartedEvent` 3,
  `ExchangeObjectUseInWorkshopRequest` 1, 2 and 5, `ExchangeObjectsAddedEvent` 1 and 4, `ExchangeObjectRemovedEvent` 2,
  `SmithmagicResultEvent` 3 and 2, `SmithmagicDetails` 1, 2 and 4, `ObjectItem`'s effects 2, `ObjectEffect` 8 and 2,
  `MarketDescriptor` 3 and 9, `MarketItemPricesRequest` 1 and 2, `MarketOffer` 1 to 5, `MarketBuyRequest` 1 to 3,
  `MarketOfferUpdatedEvent` 1, 3, 4 and 5, `DungeonExitRequest` empty, the map of the door 64 ms later.
- **Named.** `MarketItemPricesEvent`'s type is field 1, 78 in each of the 30 answers of the runes' marketplace, and its item
  field 3, the item of the request it answers, a stop's answer of no offer too. `MarketBuyResultEvent`'s offer is field 1,
  the uid each of the three purchases named; field 3 none sets. D3B reads them again as before D648, the answer's item and
  type, the result's offer: no more either field. Mapping format 35, the contract changed.
- **The history.** Measured later in the same capture, the owner opening two runes' sales history: `MarketItemHistoryRequest`
  names the item on field 1, answered 61 and 62 ms later. `MarketItemHistoryEvent`'s days are field 2, 24 and 31 periods
  a day apart over the last month, the last today's; its hours field 3, 2 and 25 periods over the last day; field 1 holds
  one period, timed as the last sale, which no step reads. Each `MarketSales` holds its quantity on 1, its average price on
  2, the item asked on 3 and its time on 4. The client's code gave each of these numbers.
- **Rejected.** Keeping the either-field reading: the capture names the fields, and an answer of no offer whose type is
  the item asked would have answered for it.
