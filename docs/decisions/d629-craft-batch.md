# The craft page's batch (D629 to D630)

A part of [the decisions](README.md); each decision has one line in [the index](../decisions-index.md).

## D629: The craft page's « Batch » tab lists every craft its filters keep, costed as one item's tab costs it, with its sale price, profit, margin, sales and profit a day, sortable by any column, the rows lacking a cost or a price last

*2026-12-02, outside the roadmap's steps, asked by the owner: which rings and amulets of levels 190 to 200 to craft, by what
sells in a month, a week or by profit, without opening them one by one. Builds on D624, D625, D627, D628. The profit a
day is superseded by D630: the owner had the column removed.*

- **The tab.** The craft page gets the farming page's two tabs: « One item », as before, and « Batch » (`CraftBatchViewModel`,
  `CraftTab`). The batch reads D624's recipes catalog and keeps the crafts whose item matches every filter: its types (chips for
  the common equipment's, measured in `docs/client.md`: amulet 1, ring 9, belt 10, cloak 17, hat 16, boots 11, shield 82, and one
  for the weapons; a menu for every type the recipes make), a level range, a profession, a text in the name and « Only with a
  known sale price ». The filters and the sort are kept in `app.json` (`AppPreferences.CraftBatch`), as the layout is.
- **A row.** Each item's cost is `CraftPlanner`'s for one, as the other tab's (buy or craft down the tree, exact lots); unknown
  prices make it a least amount with a « n prices missing » badge. The sale price is the cheapest unit of the item's own; the
  profit is the price less the cost and the margin the profit over the cost. No marketplace tax is reckoned: the tooltip says
  so. Sold 24 h, 7 d and 30 d are D627's history (`ItemHistory.Sold`, « — » without one); the profit a day is the profit times
  the 30 days' sales a day, which assumes the item sells at the market's pace, as its tooltip says. A row opens the item on
  « One item ».
- **The sort.** Every heading sorts by its column, a second press the other way; the name and the type start ascending, the
  figures descending, the profit by default. The rows lacking a complete cost or a sale price always come last, sorted among
  themselves by the column, an unknown value after a known one; then the name and the item.
- **The trips.** The tab has its own D628 buttons: « Fetch prices » takes the shown crafts and their ingredients missing a price
  or with one older than 24 hours, and the crafts without a history; « Fetch all » every item of their trees; « Fetch sales
  histories » the crafts alone; each by price times count, 100 a press as D628's. The header says how many crafts the filters
  keep; at most 150 rows are drawn, the header saying the rest.
- **Measured.** On 3.7.14.18's catalog (4 743 recipes, 7 039 items), a Debug build, 90 % of the items priced and every craft
  with a history: the tab's first opening 730 ms (naming the items and the JIT), a filter or a sort 2 to 46 ms (a chip 8 to 9,
  a level 3.5, a search 12, every type again or the whole level range 40, a sort of the whole catalog 37 to 46), every cost
  again after a price changed 95 ms. The costs are kept by item and made again only when a price changed or a trip ended.
- **Rejected.** Reckoning on another thread: the measured times stay under a frame's few. A tax constant: the marketplace's
  tax was never measured, and a guessed one would hide which figures are the market's. The profit a day by the last 24 hours:
  one day's sales are too few to rank by.

## D630: The craft and farming pages show what a price trip reads at most once every 3 seconds and all of it once the trip is over, their long lists draw only the rows in sight, and the batch loses its profit a day

*2026-12-02, outside the roadmap's steps, asked by the owner: a press of the batch's trip on many items stopped and froze the
app. The profit a day removed at the owner's request. Builds on D624, D627, D628, D629.*

- **Measured.** The owner's capture of the frozen session (16:07 to 16:12): one press of « Fetch all », 100 items, three
  marketplaces. Every request was answered: 200 prices asked, 200 answered (one unfollow unanswered, as always), 100 histories
  asked, 100 answered; the bot left the last marketplace at 16:10:26 and was home at 16:10:30, as its journal says. The trip
  neither stopped nor waited: the app did. A trip records a price or a history about every 0.55 s. Each moved the pages'
  version, and the craft page's batch made its 137 to 150 rows again (`Rows` replaced) and Avalonia laid out every one of
  them, no list being virtualized: on the owner's pack and prices (470 known, rings and amulets 195 to 200, a headless window
  of 1568 × 846, Debug), 200 changes cost 28 s of the view models and 217 s of layout and drawing, about 1.2 s of the UI
  thread for each change coming every 0.55 s. The thread never caught up while the trip went, nor for minutes after.
- **Shown every 3 seconds.** `PriceBook.Version` folds the histories' changes in with the prices' and moves at most once every
  `PriceBook.ShownEvery` (3 s), on the first change after a quiet spell; the craft batch and the farming page no longer count
  the histories themselves. Once a trip is over, `PriceFetchesViewModel` calls `PriceBook.Settle`, so that everything it
  read shows at once. The same 200 changes, at the trip's pace, now cost 1.7 s of the view models, 2 s of the farming page's
  and 9.6 s of layout and drawing over the trip's 110 s; the trip's end 0.17 s.
- **The rows in sight.** The batch's rows and the farming page's monsters and resources lay out in a `VirtualizingStackPanel`,
  as the logs do: a hundred rows made again lay out only those on screen.
- **Progress.** While a trip goes, the trip buttons say how many of its items it read, « 34 / 100 relevés »: an item's price
  (or history, for a trip of histories) seen since the trip left.
- **The bot's side** is unchanged: each price and history waits at most the bot's answer delay, an item without an answer is
  passed, a marketplace that does not open is skipped and the trip goes on, and it comes back once (D624, D626). A test now
  shows a price and a history never answered on one marketplace, then the next marketplace read, and the trip back.
- **The profit a day is removed** from the batch: its column, its sort and its texts. A sort remembered in `app.json` on that
  column gives the default order back: the profit, descending.
- **Rejected.** Reckoning on another thread: the cost was the layout, which only the UI thread does. No figures moving while a
  trip goes: a player browsing the marketplace records prices too, and the throttle covers both. A shorter delay: 3 s keeps the
  UI thread under a fifth busy at the trip's pace on the slowest list measured.
