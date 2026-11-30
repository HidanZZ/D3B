# The price trips' three ways (D601)

A part of [the decisions](README.md); each decision has one line in [the index](../decisions-index.md).

## D601: The craft and farming pages fetch in three ways, a hundred items a press, the items without a price first then the most valuable: the prices or histories missing or old, every item again ignoring what is known, and every item's sales history alone, still following each item

*2026-11-30, outside the roadmap's steps, asked by the owner: a price known but doubted could not be read again, nor a
history younger than 6 hours. Builds on D597, D598, D599, D600.*

- **The trip.** `IItemPriceTrips.FetchAsync` takes an `ItemFetchMode`: `Prices` is D600's (the price, then the history unless
  one younger than 6 hours is known on the bot's server); `PricesForced` asks both whatever their age; `Histories` asks the
  history whatever its age. The history request is sent while the item is followed (measured, D600), so that a history-only trip
  still follows each item once, the price that answers recorded as by any trip: it differs from a forced one by its purpose,
  its count and its words, not by its requests. One trip a press, one item at a time at the bot's delays, back once, D599's stops
  and skips; an item of a kind of marketplace no opening measured is left out before leaving and said. `ItemPriceFetch` gains
  `Histories`, the histories answered, which the history-only press reports.
- **The pages.** Beside « Fetch prices », whose arrow opens « Fetch all (ignore the cache) », a button « Fetch sales histories »
  (`PriceFetchesView`, `PriceFetchesViewModel`, shared by both pages). Fetch prices takes the items missing a price, with one
  older than 24 hours or, on the farming page, without a history; the other two take every drop of the monsters shown, or every
  item of the recipe tree. The craft page's « Fetch prices » no longer falls back to every item once all are fresh: « Fetch
  all » does that, and the button says there is nothing to read.
- **A hundred a press.** Each way takes at most 100 items a press: those without a price first, in the page's order, then the
  most valuable (on the farming page what the fights' drops of the item are worth for the monster it is worth most to, on the
  craft page its price times its count in the whole tree). The items a press of the same way read go after the others, so that
  the next press takes the rest, until the whole list was read and the order starts again. Each tooltip says how many items
  the press reads and, past 100, how many there are and that another press reads the rest; a disabled one says why, as D598's.
- **Rejected.** A history-only trip that sends the history request without following the item: the client never does, and the
  server's answer to an unfollowed item was never measured. A forced flag on the page's lists only, the trip unchanged: it would
  still skip a history younger than 6 hours. A higher cap: a trip of 100 items already takes minutes at the bot's delays.
  Taking the same top 100 at every forced press: a list longer than 100 could never be read whole.
