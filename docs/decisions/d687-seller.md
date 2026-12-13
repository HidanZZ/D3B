# The seller (D687)

A part of [the decisions](README.md); each decision has one line in [the index](../decisions-index.md). The marketplaces'
prices are [D619](d619-marketplace-prices.md); smithmagic's restock, which buys, [D621](d621-smithmagic-restock.md); the
marketplaces' kinds and trips [D624](d624-craft-and-farming-data.md); the 3.8.2.5 market fields [D649](d648-merge-main-1-5-2.md).

## D687: The « Vendeur » activity stands in a marketplace's sell tab and keeps the player's own lots of the profile's items 1 kama under the cheapest competitor, never under a floor per unit, for a tax it earns back, at most N changes an hour; it puts new stock on sale, records each sale, and stops an item on any refusal

*2026-12-13, outside the roadmap's steps, asked by the owner, who sells « Beau cadeau de Nowel » (27735) by lots of 100 on
Dakal. Measured on his capture of 2026-12-13 (3.8.4.8, 2 min): the sell tab opened, a lot put on sale, prices changed,
a lot withdrawn.*

- **The messages** (measured; `market.proto`, the pins of 3.8.2.5, 3.8.3.7 and 3.8.4.8, whose schemas are the same; mapping
  format 36). [Client 3.8.4.8](../client.md#client-3848) lists them with what is still guessed or unseen.
  - The sell tab opens from the marketplace's buy tab by `NpcActionRequest` { actor −1, the map, action 5 }; the server
    sends `ExchangeLeave`, then `MarketSellerStartedEvent` (`kgc`): the marketplace's description, now with its tax (2.0),
    its tax on a price change (2.0), its most lots (432) and its unsold hours (672), and the player's lots (`MarketOwnLot`,
    `kgc.kga`: seconds left, price, the object's uid, item and quantity). Action 6 goes back to the buy tab.
  - `MarketSellerPricesRequest` (`kip`) asks an item's cheapest lot of each size, `MarketSellerPricesEvent` (`kic`)
    answers with its average price. **The player's own lots are among them**: a lot repriced to 265,471 was the cheapest
    listed next, a lot of 10 put on sale at 25,999 too, and after the withdraw the cheapest was 26,000 again.
  - `MarketSellRequest` (`keq`: stack uid, quantity, price) puts a lot on sale: the kamas drop (`KamasUpdateEvent`), then
    `MarketLotAddedEvent` (`kdz`), the stack's quantity, the weight and `MarketSellResultEvent` (`kiq`) true, within 58 ms.
  - `MarketPriceChangeRequest` (`keb`: the lots' uid, quantity and new price) changes prices: the kamas drop, then
    `MarketPricesChangedEvent` (`kfr`: each lot's price, quantity, uid and its time reset to 28 days). No result message.
  - The withdraw is `ExchangeObjectMoveRequest` { uid, −quantity }: `MarketLotRemovedEvent` (`keo`) and
    `MarketWithdrawResultEvent` (`kfk`) true.
  - **Unseen:** the sale's notice (nothing sold during the capture), a refusal (`kiq` or `kfk` false), a price raised.
- **The tax.** Measured on the capture, 2 % of the new price, rounded to the nearest kama, on a listing and on every price
  change, lowered or raised: 25,999 → 520, 61,870 → 1,237, 84,990 → 1,700, 20,980 → 420 for listings; 4 lots at 265,471 →
  21,236, a lot at 915,340 → 18,307, 3 lots at 29,997 → 1,800 for changes. The descriptor says 2.0 and 2.0, which the
  activity reads (`OpenMarketplace.TaxPercent`, `ChangeTaxPercent`), 2 % when absent (`SellerPricing.MeasuredTaxPercent`).
  - Dofus 2.18's notes ([Griffes Kanigroula](https://www.dofus.com/fr/mmorpg/actualites/maj/418606-griffes-kanigroula/details))
    said 2 % on a listing, 1 % on a lowered price, 1 % + 2 % of the rise on a raised one, a change resetting the duration.
    Dofus 3's lowered prices measure 2 %, not 1 %: the measure wins. A raise is unmeasured; the activity never raises.
  - The 3.5 devblog ([HDV et pierres d'âme](https://www.dofus.com/fr/mmorpg/actualites/devblog/billets/1767381-maj-3-5-hdv-pierres-ame))
    announced a chat message on each sale and a sales history; neither was in the capture.
- **The pricing** (`SellerPricing`), for each item and lot size of the profile, per unit across sizes:
  - Only the player's cheapest lot of the item and size **leads**; the others keep their price.
  - The cheapest listed (C) at or above the lead: it leads, nothing done.
  - Under it: the target is C − 1. Under the floor × size: the lot stays where it is (moving it to the floor would not
    undercut), the journal says so once, and the item's line warns until the market moves back above the floor.
  - The tax of the target over what it keeps above the floor (target − floor × size): skipped, said once per target with
    the tax. Otherwise repriced; the journal says the old and new prices and the tax paid.
  - **The war guard:** at most `MostChangesPerHour` changes an item an hour (6; 1 to 60). Past it the item waits until the
    oldest change is an hour old, said once and shown as a warning with the minutes left.
- **Sales.** A lot of the player's that the tab no longer lists, or that is priced under the cheapest listed while the
  cheapest is another's (C is everyone's), is taken as sold: recorded (`SalesBook`, `SoldLot`: time, server, item,
  quantity, price), said in the journal and never touched again; the next lot leads and undercuts at once. A lot removed
  (`MarketLotRemovedEvent`), an offer of the item followed changing (`MarketOfferUpdatedEvent`) or the tab closing ends the
  wait at once. The database keeps the sales (`Sales`, `SaleRecorder`) for a later report. A lot that expires unsold would
  be counted as sold: the capture shows no expiry.
- **New stock** (per item, off by default): while the item's lots are under its `MostLots` (5; 1 to 100) and the
  marketplace's own limit, a lot of each size is put on sale from the smallest stack that holds it: at the lead's price if
  the player has one (never under himself), else C − 1, never under the floor, else the cheapest price per unit of the
  other sizes, else the average, times the size. The bank: in the sell tab the client lists the bags and the bank as one
  inventory, and the activity puts on sale any stack it knows; no bank trip is made, since the bank's stacks are listable in
  place. Unverified: the client's `iwm`, unmapped, which it sends before the tab opens.
- **The checks:** every `CheckSeconds` (20; 5 to 600), drawn ±25 % with the activity's own `Random`. The one exception to
  D152's « no delay drawn at random », asked by the owner: a fixed beat would show.
- **Safety:**
  - Never lists nor reprices under the floor; touches only the profile's items, and only lots the tab lists as his.
  - A refusal (`kiq` false), no answer within `Delays:Answer` or an answer that does not list the lot at its new price
    stops the item, with a warning and a journal line saying why; every item stopped fails the run.
  - The player's hand in the sell tab (a listing, a price change, a withdraw) pauses the run (`PlayerActions`); after it,
    the lots known are read again, a withdraw by hand never counted as a sale.
  - The activity plays in the open marketplace (`PlaysInOpenDialog`). Away from it, it goes to the nearest marketplace of
    the first item's kind (`Marketplaces.FindAsync`, which `MarketTrip` shares), opens it and its sell tab.
- **The profile:** a list of items (`SettingKind.ItemSale`, `ItemSale`: item, floor per unit, lots of 1/10/100, new stock,
  most lots), the check's seconds and the changes an hour. A profile saved without the lots, the stock or the most lots
  reads all three sizes, no stock and 5. The app draws a row per item (`ItemSalesFieldViewModel`), added from a search box.
- **The live view:** the character tab lists the activity's counts: per item its floor, the changes this hour, the sold
  today; per size the player's lead and the cheapest competitor, or none of his. Warnings: stopped, the war guard, at the
  floor, the tax. Every price, the floor included, is in plain kamas written `2 000 K`, as `KamasText` writes them. When
  the marketplace's cheapest is the lead's own price, no competitor's price is known: the line says the lead is the
  market's cheapest. The session block (fights, deposits, gathered items) is hidden for the seller.
- **Rejected:**
  - Repricing every lot of the player's: the owner's rule, one lead per item and size, keeps the others' price and tax.
  - Moving a lot to the floor when C is under it: it would not sell before C's lot and costs the tax.
  - A tax model on the chance of the next sale: nothing measures that chance; the activity keeps the owner's minimum, the
    tax never over the gain above the floor.
  - A bank trip for stock: the sell tab lists the bank's stacks.
