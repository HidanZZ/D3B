# The price trips' pace (D617)

A part of [the decisions](README.md); each decision has one line in [the index](../decisions-index.md).

## D617: A price trip reads every item of its press in one trip, at a pace the settings choose, normal, fast or very fast, never under 120 ms between two requests, and a press stops it, the character coming back with what it read

*2026-12-02, outside the roadmap's steps, asked by the owner: 600 items took six presses of D614's hundred and about 11 minutes.
Supersedes D614's hundred a press and the « n / 100 » of D616's progress; builds on D151, D605, D610, D612, D613, D614, D616.*

- **Measured.** The owner's capture of 2026-12-02 16:07: 100 items in about 110 s, a price or a history every 0.55 s. Each item
  is followed, its price answered within 60 ms, then `BotDelays.BetweenSteps` (0.5 s), then its history, answered, then 0.5 s:
  1.12 s an item, the waits nine tenths of it.
- **No cap.** `PriceFetchesViewModel` gives each press its way's whole list, the items without a price first then the most
  valuable (D614's order); `AtMost`, the turn of the items a press read and the « press again for the rest » line are removed.
  Each tooltip says how many items and about how long they take, « 600 objets, environ 4 min », from
  `IItemPriceTrips.DurationOf`: two requests an item, each 60 ms of answer and the pace's wait, the journeys aside. The
  progress, « n / N relevés », stays (D616).
- **The pace.** `BotDelays.MarketPace` (`Delays:MarketPace` in `app.json` and the host's configuration: `Normal`, `Fast`,
  `Fastest`, unset for normal) gives `BotDelays.BetweenMarketRequests`: `BetweenSteps` at the normal pace, two fifths of it fast,
  a fifth of it very fast, never under `BotDelays.LeastBetweenMarketRequests`, 120 ms, twice the server's measured answer. With
  the measured delays: 500, 200 and 120 ms, so that 600 items take about 672 s (11 min 12 s), 312 s (5 min 12 s) and 216 s
  (3 min 36 s), 2.2 and 3.1 times faster. Only `MarketTrip`'s trip of several stops, the craft and farming pages' trips, reads
  it, as it leaves, so that a pace chosen applies to the next trip; the runes' trips, the refresh of an open marketplace and every
  other behavior keep `BetweenSteps`. The requests stay serial: one sent, its answer awaited at most `Delays:Answer`, then the wait.
- **The setting.** Settings, Bots, « Relevés HDV »: « Vitesse de relevé HDV », three segments and an arrow back to normal. Its line
  says that faster requests look less human and raise the risk of detection. « Restore the delays » keeps the pace, as it keeps
  the display time.
- **Stopping.** While a trip goes, « Arrêter » beside its progress cancels the token `IItemPriceTrips.FetchAsync` takes, which
  now ends the reading rather than the behavior: `MarketRefresh.AskAsync` stops before the next item and no longer follows the
  one shown, `MarketTrip` leaves the marketplace, skips those it has not reached and comes back to where it started, its
  workshop and item included. What it read is recorded as it is answered, so that it is kept.
- **Rejected.** A higher cap: any cap splits a long list over presses the player must count. Lowering `BetweenSteps` for the
  trips: it is the floor every activity measured (D154), and the setting's slider would lower the harvests and banking with it.
  Requests in parallel, or sent before the last is answered: the client never does, and the server's answer to them was never
  measured. A fixed floor of the very fast pace at 100 ms, a fifth of 0.5 s: almost as fast as the server answers. A stop that
  cancels the behavior: the character would stay in the marketplace, far from its workshop.
