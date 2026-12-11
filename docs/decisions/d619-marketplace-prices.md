# The marketplaces' prices (D619)

A part of [the decisions](README.md); each decision has one line in [the index](../decisions-index.md).

## D619: Every price a marketplace lists through D3B is kept by game server and item, the freshest, in D3B's database, and a character's open marketplace can be asked for a list of items one at a time, as the client asks them

*2026-11-29, outside the roadmap's steps, the owner's ask with smithmagic's workspace: the runes' prices from the marketplace, as his
earlier tool's market proxy and price cache read them. Builds D60, D62, D66, D145, D617; D620's workspace reads them.*

- **Measured** on the owner's capture of 2026-11-29 21:25 local, client 3.7.14.18, read with `scripts/capture.cs --frames` and a
  decoder never committed that printed only ids, numbers and the history's times: the runes' marketplace, then the resources'. Its
  use opens it to buy (`MarketBuyerStartedEvent`, `jyt`): its item types first (8 for the runes', rune type 78 among them; 68 for the
  resources'), its lots in the seventh field, 1, 10, 100 and 1000 in both. An item clicked is asked by `MarketItemPricesRequest`
  (`kcy`: the item, then whether to follow it), 25 items, each answered 60 ms later by `MarketItemPricesEvent` (`jzs`: the offers,
  the item's type, the item): a rune's or a resource's one offer lists the cheapest price of each lot, 0 for a lot nobody sells. The
  client stops following the item shown and follows the next in the same millisecond, the server answering the stop with no offer.
  The history (`MarketItemHistoryRequest`, `iqp`, answered by `MarketItemHistoryEvent`, `ire`) lists 21 hours and 30 days, each an
  average price of one, the item, its time in ISO 8601 and the quantity sold. `MarketSellerStartedEvent` (`kao`), the other message
  holding a marketplace's description, is paired by structure, no capture opening one; the earlier tool's 3.6 notes held the same
  shapes under other numbers. Pinned for 3.7.14.18, mapping format 30; `scripts/mapping.cs` holds with the 5 captures, 0 frames not
  understood.
- **A price.** An item's price is its cheapest price of one over the lots of every offer, the lot's price divided by its size rounded
  up, the smaller lot on a tie, with the lot and when it was seen (`ItemPrice`, the contract D620 reads). A lot of 1000 often wins:
  the workspace shows the lot beside the price.
- **Passive.** Every answer a marketplace gives through D3B is recorded, the player's clicks as much as the bot's
  (`MarketObserver`), into `ItemPrices`; an older price never replaces a fresher one.
- **By server.** Each game server has its own marketplaces: a price is kept by the server the connection phase's selection named
  (`GameAccount.ServerId`) and the item. `IItemPrices`, which names no server, gives those of the server a character was last chosen
  on, else the freshest's as the database gives them back, the owner playing one server at a time.
- **Kept** in D3B's database (`Prices`, migration `MarketPrices`), as the resources' growing back is (D145): what the bots learn, not
  what the player makes. Rejected: a JSON file in the project, as D618's setups, which are the player's work.
- **Refresh.** `IMarketRefresh.RefreshAsync` asks the marketplace a character has open to buy from for a list of items, a behavior
  of its bot: as the client does, it stops following the item shown and follows the next, waits for the answer at most
  `Delays:Answer`, then `Delays:BetweenSteps` before the next item, never a burst; the last item is no longer followed once
  answered. It stops, its prices kept, as soon as the marketplace closes. The player closing it, or browsing it, is not the player's
  hand (D66): the bot stays free. `CanRefresh` and `CanRefreshChanged` tell the app when a character's marketplace is open.
- **Rejected.** Asking for the whole type's list and every item of it at once, as a scraper would: the client never does, and the
  owner's ask is the runes of a forge. Recording the follow's later changes: no capture shows one.
