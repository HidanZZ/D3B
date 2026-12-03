# The marketplace's sales volume (D613)

A part of [the decisions](README.md); each decision has one line in [the index](../decisions-index.md).

## D613: Every item's sales history the marketplaces give is kept by server, replaced by the latest, a price trip asks it right after each price unless one younger than 6 hours is known, and the farming page says what the marketplace sells a day and the days selling the fights' drops takes, flagged past 7 days

*2026-11-30, outside the roadmap's steps, asked by the owner: the farming estimator should say whether the loot it forecasts
can be sold. Builds on D605, D610, D611, D612.*

- **What was measured.** The owner's capture of 2026-11-29 (client 3.7.14.18) opens one history, a rune's, read with a decoder
  never committed (`docs/client-game.md`, "The game, at the marketplace"). The request holds the item's id alone; the client sent
  it while it followed the item, 1.8 s after a purchase of it. The answer came 60 ms later: 21 hours and 30 days, each the average
  price of one in kamas, the item, the time of the period's last sale in UTC to the nanosecond, and the items sold, not lots. An
  hour without sales is left out; the days are UTC's calendar days, the last today's so far, whose quantity is exactly the sum of
  today's hours. No other capture opens a history; whether an item must be followed to be answered was not tried, so the bot asks
  it while the item is followed, as the client did.
- **Kept.** `MarketObserver` records every history answer into `ItemHistories` (`IItemHistory`), as it records the prices: by
  the connection's server (`GameAccount.ServerId`) and the item last asked on the connection, the client's request or D3B's,
  since an item never sold has a history of no period, which names no item. The latest answer replaces the item's two series.
  `HistoryRecorder` keeps them in D3B's database, table `Histories` (migration `SalesHistories`), each series as
  `time:price:quantity` triples, the time in Unix milliseconds. `IItemHistory` gives those of the server `IItemPrices` gives.
- **Asked.** A trip for items' prices (`IItemPriceTrips`, the farming and craft pages' « Fetch prices ») asks each item's history
  right after its price is answered, the item still followed, one more request at the bot's delays (`Delays:BetweenSteps` before
  it, `Delays:Answer` for the answer, `Delays:BetweenSteps` after), unless the item's history on the bot's server is younger than
  6 hours (`ItemPriceTrips.HistoryFreshFor`). The runes' trips and the refresh in an open marketplace do not ask it.
- **Reckoned.** `ItemHistory` gives the items sold over the 24 hours before it was read (the hours'), the items sold a day over 7
  and 30 days and the average price over each, weighed by the quantities (the days'), and the days selling a count takes at the
  30 days' rate. A window runs from midnight UTC 6 or 29 days before the reading to the reading, so that today's sales so far
  count over the part of today gone by, not as a whole day's.
- **Shown.** Each drop of the farming page's monsters and each resource gains « Sold/day », the 30 days' average, its tooltip
  the last 24 hours, the 7 days' average, both average prices, the history's age and the month's sales day by day as a line; and
  « Days to sell », the expected count over N fights over the 30 days' rate, in red past 7 days (`FarmingViewModel.OversuppliedAfterDays`),
  « ∞ » for an item no one bought in a month. An unknown history shows « — » and counts in the page's notice beside the prices
  missing; « Fetch prices » takes those items too. The monsters stay ranked by worth; the resources may be sorted by worth, by
  the sales a day or by the days to sell, those without a history last.
- **Rejected.** Keeping every answer as a time series of its own: the server gives the last month again at each answer, so
  the latest holds all an older one does but its oldest days. Asking the history at every price read, the runes' trips and the
  refresh included: one more request an item for figures the farming page alone reads, and a history changes little in 6 hours.
  Counting today's partial day as a whole day in the averages: an item would look slower to sell in the morning than at night.
  Ranking the monsters by a value capped by what sells: it mixes a forecast of drops with one of the market; the days to sell
  beside the worth let the player judge.
