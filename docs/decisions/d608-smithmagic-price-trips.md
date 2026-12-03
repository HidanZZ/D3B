# Smithmagic's price trips (D608)

A part of [the decisions](README.md); each decision has one line in [the index](../decisions-index.md).

## D608: The runes' prices are refreshed by a trip to the nearest runes' marketplace and back, from the button anywhere, before a run whose setup's prices are missing or too old, between two runes when asked, and at every restock

*2026-11-30, outside the roadmap's steps, the owner's ask after D607: the player never goes to the marketplace by hand for the
prices. Builds D605, D606, D607; leans on D2, D79, D83.*

- **The trip** (`MarketTrip`, `D3B.Bot.Market`): D607's trip made generic. It remembers where it started, the map and, from a
  workshop with an item in it, the workshop's element and the item; it does not leave when it could not come back
  (`NoWorkshop`) or reach a runes' marketplace (`NoMarketplace`); it leaves the dialog it is in, goes to the nearest marketplace
  as banking goes to a bank, makes the caller's purchases if any, reads each price not listed by them as `IMarketRefresh` does,
  one request at a time with the bot's delays, leaves, comes back to the map and, from a workshop, opens the same element and
  puts the same item in. Any failure ends it where it stands (`MarketTripEnd`), never a second try; the step it is at
  (`MarketTripStep`: to the marketplace, buying, reading n of m, back) is shown as it goes. The restock (`RestockTrip`) is now
  its purchases over that trip.
- **The button** (« Refresh rune prices », the workspace's costs): with a buying marketplace open that sells runes, it asks it in
  place, as before; during a smithmagic run, it asks the run, which makes the trip between two runes, before choosing the next,
  never with one in flight (`SmithmagicActivity.RefreshPrices`); otherwise it sends an idle bot on the trip (`IPriceTrips`, a
  behavior of the bot) for the runes of the setup shown and every setup saved, each once. It is disabled, saying why, while the
  character is disconnected, fights, was taken over, or runs another activity or behavior; its label says « Fetch prices at the
  HDV » when it will walk there.
- **Before a run**: a setup has `RefreshPrices` (on by default, a setup saved before too) and `PricesMaxHours` (12 by default).
  On the first step of a run on an item, when a rune of the setup has no price or one older than that, the run makes the trip for
  all of them, then forges; once an item, so that a rune nobody sells never sends it back. A failure ends the run with its reason
  (`SmithmagicEnd.Prices`, `SmithmagicSession.PricesEnd`): away from the workshop as final, the item in the bags; at the start
  (no marketplace reachable) as a stop, the setup's option the way to forge anyway.
- **At a restock**: once its purchases are over, the trip reads every other rune of the setup, so that the run's costs stay fresh;
  the automatic cap still reads the prices known before the trip (D607).
- **The workspace**: the run's panel shows a trip's steps (to the marketplace, buying for a restock, prices, back) with « Reading
  prices 12/40 » under them, for a run's trip and for the button's; the costs say how old the oldest price of the setup is, and
  the hint of stale prices counts those older than the setup allows rather than a day; the setup's restock section holds the
  option and its hours.
- **No global max age.** The settings' Bots section holds what every bot respects on the machine (the client's display, the
  delays, the bank); the age a setup tolerates is the setup's, as its budgets and pace are, and the hint reads the setup's own. A
  global value beside it would be a second source for the same threshold.
- **Not measured in game**: nothing of it ran in the game; tested on the fake game and in headless drawings only. The bot's own
  price listings were already the client's measured sequence (D605); the trip from a map that is not a workshop, and its return
  there, are new and never seen in game.
- **Rejected.**
  - Reading only the stale runes: the trip is made anyway, and the setup's every price is as cheap to read once there.
  - Trying again a trip that failed, or after a rune nobody sells: the run would loop on a marketplace it cannot use.
  - A refresh in the middle of a rune: a rune sent is never cut (D603); the request waits for the next step.
  - Going on with stale prices when no marketplace is reachable: the setup asked for fresh ones; it says so, and its option
    turns it off.
  - The trip as an activity of its own: it would stop a smithmagic run to run, and lose the run's place between two runes.
