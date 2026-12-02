# The craft page's batch (D602)

A part of [the decisions](README.md); each decision has one line in [the index](../decisions-index.md).

## D602: The craft page's « Batch » tab lists every craft its filters keep, costed as one item's tab costs it, with its sale price, profit, margin, sales and profit a day, sortable by any column, the rows lacking a cost or a price last

*2026-12-02, outside the roadmap's steps, asked by the owner: which rings and amulets of levels 190 to 200 to craft, by what
sells in a month, a week or by profit, without opening them one by one. Builds on D597, D598, D600, D601.*

- **The tab.** The craft page gets the farming page's two tabs: « One item », as before, and « Batch » (`CraftBatchViewModel`,
  `CraftTab`). The batch reads D597's recipes catalog and keeps the crafts whose item matches every filter: its types (chips for
  the common equipment's, measured in `docs/client.md`: amulet 1, ring 9, belt 10, cloak 17, hat 16, boots 11, shield 82, and one
  for the weapons; a menu for every type the recipes make), a level range, a profession, a text in the name and « Only with a
  known sale price ». The filters and the sort are kept in `app.json` (`AppPreferences.CraftBatch`), as the layout is.
- **A row.** Each item's cost is `CraftPlanner`'s for one, as the other tab's (buy or craft down the tree, exact lots); unknown
  prices make it a least amount with a « n prices missing » badge. The sale price is the cheapest unit of the item's own; the
  profit is the price less the cost and the margin the profit over the cost. No marketplace tax is reckoned: the tooltip says
  so. Sold 24 h, 7 d and 30 d are D600's history (`ItemHistory.Sold`, « — » without one); the profit a day is the profit times
  the 30 days' sales a day, which assumes the item sells at the market's pace, as its tooltip says. A row opens the item on
  « One item ».
- **The sort.** Every heading sorts by its column, a second press the other way; the name and the type start ascending, the
  figures descending, the profit by default. The rows lacking a complete cost or a sale price always come last, sorted among
  themselves by the column, an unknown value after a known one; then the name and the item.
- **The trips.** The tab has its own D601 buttons: « Fetch prices » takes the shown crafts and their ingredients missing a price
  or with one older than 24 hours, and the crafts without a history; « Fetch all » every item of their trees; « Fetch sales
  histories » the crafts alone; each by price times count, 100 a press as D601's. The header says how many crafts the filters
  keep; at most 150 rows are drawn, the header saying the rest.
- **Measured.** On 3.7.14.18's catalog (4 743 recipes, 7 039 items), a Debug build, 90 % of the items priced and every craft
  with a history: the tab's first opening 730 ms (naming the items and the JIT), a filter or a sort 2 to 46 ms (a chip 8 to 9,
  a level 3.5, a search 12, every type again or the whole level range 40, a sort of the whole catalog 37 to 46), every cost
  again after a price changed 95 ms. The costs are kept by item and made again only when a price changed or a trip ended.
- **Rejected.** Reckoning on another thread: the measured times stay under a frame's few. A tax constant: the marketplace's
  tax was never measured, and a guessed one would hide which figures are the market's. The profit a day by the last 24 hours:
  one day's sales are too few to rank by.
