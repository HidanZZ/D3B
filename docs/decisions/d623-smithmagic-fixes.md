# Smithmagic's fixes after the owner's runs (D623 to D628)

A part of [the decisions](README.md); each decision has one line in [the index](../decisions-index.md).

## D623: A smithmagic run x3 waits two fifths of D3B's pause after a rune, counts its exo tries, opens the workshop again after an impossible answer or a rune the slot kept, leaves a line whose rune is out, and prices, restocks and lists only the runes DofusFM may pick

*2026-12-04, outside the roadmap's steps, the owner's six reports after his runs of 2026-12-03 and 2026-12-04. Refines D603,
D606, D607, D608, D609.*

- **Measured** on the owner's capture of 2026-12-03, 22:12 to 00:30, client 3.7.14.18, by throwaway probes printing message
  names, ids, timings and counts only. 958 runes sent at x3: 567 to 579 ms between two (medians), of which the server's answer
  took 64 ms (median), 137 ms at most; the rest was D3B's pause of 500 ms. 19 answers (`kco`) held result 0 and nothing else, in
  two episodes, at 00:08:59 and 00:10:11: each time the server had put the rune sent in the workshop's slot under a uid of its
  own (`kch`) and never taken it back (`kcx`), and every rune after it was refused, « Forgemagie impossible », no rune spent; the
  player left the workshop and opened it again, which ended it. The bot read such an answer as the previous result and counted a
  rune not spent. The journal of 2026-12-04 at 00:14:05 paused on « … the normal rune for characteristic 19, but its live stack is
  unavailable »: the last Rune Po was passed at 00:14:04, and that setup restocks nothing. The journal of 2026-12-03 shows a price
  trip at each start, 23:55, 23:56 and 23:57: the setup's runes were every tier of each line, and a Pa or Ra rune nobody lists
  never has a price, which made the prices always missing; the restock bought four such tiers.
- **The pace** (refines D606). The pause after a rune is the run's own (`BotActivity.PauseAfterStep`), not D3B's between steps
  plus its own: x1 three of D3B's pauses, as before; x2 one, x3's time before; x3 two fifths, about 264 ms a rune measured
  against 568, about half; never under 150 ms, above the slowest answer measured. One rune is in flight at a time: the next is
  sent only once the last one's result came, whatever the pace.
- **The exo's tries** (refines D606). `SmithmagicSession.ExoAttempts` and `ExoKamas` count an exo run's exo runes and their
  price; the workspace says « Essais d'exo : N · K dépensés » beside the runes from the run's start, and the summary keeps it.
  A new run starts at 0.
- **A stale workshop** (refines D603). An answer of result 0 or with no item is « impossible »: no rune is counted; the run leaves
  the workshop, opens it again with the item, which reads every stack anew, notes it in the journal, and tries again; a second
  such answer in a row stops it, naming the rune. A rune the slot took and did not give back after a result opens the workshop
  again the same way before the next rune, noted too.
- **A rune out** (refines D607, D609). Without a restock, a line whose rune is out is left as it is, noted in the journal with
  the rune and the line, and the run goes on with the others; it is chosen again once another item is in. Only an exo's rune
  out stops the run. With a restock, it is bought as before.
- **The usable runes** (refines D607, D608, D609). `DofusFm.UsableRunes` walks each line with a target from 0 to its target or
  its maximum, as the chooser would: the goal's tier that fits, the precise tiers above, the damage's normal rune; every
  goal's normal rune and the wisdom's, which pay for an overmage, a goal rune's or one the item came in with; then the exo's
  rune. `SmithmagicSetup.RunesOf` reads the setup against the item's lines into that list once for a start, a restock and the
  workspace: the prices' age before a run and a refresh ask them only; a restock buys and reads only them; the workspace lists
  them only for the restock, a hidden rune's lot and cap kept in the setup. A resistance line of 10 uses its normal rune only.
- **Rejected.** A fixed pause in milliseconds: it would not follow D3B's pause when the settings change it. Sending the next rune before the result: the server refuses a rune while another is in
  the slot, which is the very failure measured. Waiting on a stale answer for the next result: the server sends none. Retrying an
  impossible answer more than once: twice in a row was never cured in the capture without the player.
- **Not measured.** A reopening by the bot in game: tested on the fake game, as the player's was seen; the 150 ms floor in game.
  The x1 and x2 times before were not measured, only reckoned from D3B's pause.

## D624: A smithmagic pace says its pause in ms and a custom pace waits the player's own, from 150 to 10,000 ms

*2026-12-04, outside the roadmap's steps, the owner's ask after D623. Refines D606, D623.*

- **The presets said** (refines D606). Each of x1, x2 and x3 says beside its name the pause it waits after a rune at the bot's
  pause between two steps now, « x1 1500 ms », « x2 500 ms », « x3 200 ms » at 500 ms; the workspace reads the bot's pause on
  each of its reads, so a pause changed in the settings shows at once.
- **A custom pace** (refines D623). A fourth choice, « Perso », waits the setup's own pause (`SmithmagicSetup.CustomPause`, in
  ms) whatever the bot's: a pause under 150 ms is raised to it, the floor D623 measured, one over 10,000 ms lowered to it. A
  pause typed chooses it, and both are saved at once with the setup as a pace is. A setup saved before has its preset and
  500 ms, D3B's default pause, should the player choose « Perso ».
- **Rejected.** A custom pause as a share of the bot's: the owner asked for milliseconds, and D623's presets already follow the
  bot. No upper bound: a typo of a zero too many would stall a run for minutes between two runes.

## D625: A smithmagic run whose rune is out, the setup not restocking, stops again, saying which rune and which line to restock by hand

*2026-12-04, outside the roadmap's steps, the owner's ask after D623. Supersedes D623's « A rune out »; refines D607.*

- **Stopped** (supersedes D623's « A rune out »). A rune DofusFM picks that no stack holds, the setup not restocking, stops the
  run, as an exo's rune out already did: the owner wants to see it and restock, not a line left behind his back. The line is
  no longer left as it is and no journal note is written.
- **Said.** « Plus de Rune Po pour la ligne Portée : réapprovisionne-la à la main puis relance. », in English and Spanish too,
  the rune and the line by their names: the run's status and its summary say it (the report's doing and end), the card's
  problem says it (the failure's reason), and the journal's line for the run's end holds it in the app's language (the
  failure's message, in the system's language, as the journal's notes). It replaces « … live stack is unavailable », DofusFM's
  own reason, which the log keeps. The session ends as `SmithmagicEnd.RuneOut`, naming the line
  (`SmithmagicSession.EndCharacteristic`): the summary's title is « Arrêté : plus de runes pour <ligne> », not « En pause :
  l'atelier n'était pas comme prévu ».
- **Unchanged.** A setup that restocks buys the rune as before (D607, D609).
- **Rejected.** Leaving the line and going on (D623): the owner found it hid a rune out until the run's end. A journal note
  beside the stop: the end's own line says it already.


## D626: A marketplace is left once the client had its display time, a profile's smithmagic shows its costs, and a restock lists only the runes it buys

*2026-12-04, outside the roadmap's steps, the owner's run of build dc250f35 with the « fm » profile on the Anneau de Padgref,
exo PM, 13 lines. Refines D132, D607, D608, D609 and D623.*

- **Measured.** The owner's capture of 4 December 2026 10:27, client 3.7.14.18: each of the three trips to the runes'
  marketplace, a price trip of 31 runes and two restocks, was left in the millisecond the server answered the last item's
  unfollowing (`MarketItemPricesEvent` and `ExchangeLeaveEvent` at 01:44.012 and 01:44.013, 02:41.236 twice, 03:15.306 twice). The
  server closed each, but the client kept the window on its screen and the workshop opened over it: the player closed it by
  hand 2.9 s after the first (his own `DialogLeaveRequest`, unanswered). The player's own leaves, in the captures of 3 December,
  close it, the server answering the same `ExchangeLeaveEvent`. In the capture of 3 December 22:12, the bot's four trips
  between 01:40 and 01:45 were left the same way, in the millisecond of the last answer.
- **So** `MarketBuying.LeaveAsync` waits the client's display time (`Delays:Display`, 0.5 s measured) before it leaves a
  marketplace, as banking did for the same symptom (D132). Every leave of a marketplace goes through it: the restocks', the
  price trips', the craft and farming trips' (D610, D612). Not yet seen closing in game.
- **Costs.** The journal of 4 December 10:30: `ActivityStartedEntry` « fm », then `StateEnteredEntry` « fm », state
  « Smithmagic »: the profile is a behavior whose node plays the smithmagic, and the app looked for a `SmithmagicActivity` as
  the run's activity, found the behavior, and read an empty session: « 0 K », no runes, no run's panel, no summary.
  `BotActivity.Playing` names the activity whose work the app shows: itself, or for a behavior the activity its node plays,
  else the last one played, kept once the node is left or the run over. The workspace, the run's toast and the character's
  tab read it; the panel's costs, its runes, its summary and the price refresh between two runes follow a profile's run as
  they follow the activity started from the tab.
- **Restock's prices** (refines D623). The same capture: each restock bought one rune, then read 18 prices, every usable rune
  of the setup. A restock now lists only the runes it buys, each just before its purchase, which records its price; the
  prices too old before an item's first rune are still read by the restock due then, in their own trip's stead (D609).
- **Rejected.** Waiting for the unfollowing's answer alone: 60 ms, still under what the client needs to draw, as D132 measured
  for the bank. A text for each profile: the run's panel is the activity's, whichever started it.

## D627: Each object's smithmagic totals are kept by its uid, and a run started again on it goes on with them

*2026-12-04, outside the roadmap's steps, the owner's request after a run stopped by an error and started again on the same
item, whose runes, kamas and exo tries started from 0. Refines D603, D618 and D623.*

- **Key: the object's uid.** The server keeps it while the object goes from the bag to the workshop and back: in the owner's
  capture of 4 December 10:27, the Anneau de Padgref (13642) is put in four times, twice by the player and twice by the bot
  after its restocks, always as uid 4380699 (`ExchangeObjectMoveRequest` and `ExchangeObjectsAddedEvent`), its effects
  changed between; in the capture of 3 December 22:12, two Anneaux de Padgref, two uids, 6679192 put in ten times and 5953068
  four times. The restock already brings the item back by its uid (D609). The key is the uid with the item, so that a uid of
  another server is never taken for it.
- **Kept** in D3B's database, as the exo runs are (D618): `SmithmagicItems` (`SmithmagicItemRecorder`), one row an object,
  written after each rune: each rune passed with its kamas, the kamas, the runes of no price, SC, SN, EC, the exo tries and
  their kamas, the exo run it is in, the time spent forging (between the runes of a run, not between runs), the first and the
  last rune. `SmithmagicItems` holds them in memory for the bots; a run adds each rune to its object's totals.
- **Exo counted once.** The object's exo run not over goes on: a run started again on it continues the same `ExoRun`, its
  tries and kamas, so the measured rate counts one run of the object, its tries once each. The session keeps the run's own
  tries and kamas; the object's totals add what each rune added to the exo run.
- **Shown.** The costs panel says the object's totals, « Cet objet : 1 240 runes · 3 450 000 K · 37 essais d'exo », the first
  and last rune, the time and the outcomes in its tip, beside the run's own; the summary says them too. The object is the one
  in the workshop, else the run's last. **Remettre à zéro** forgets them after a question: the next rune starts again from
  zero, with a new exo run; the exo runs stay in the rate. Another object of the same item has its own totals.
- **Rejected.** The setups' JSON files: they are the player's work, shared and exported (D603, D606); these totals are
  measured, as the exo runs and prices are. The item's id as the key: two objects of one item would share their totals.

## D628: A journey tries a change again, up to 3 times, when the client did not follow its walk, as when another player goes through the same door

*2026-12-04, outside the roadmap's steps, the owner's runs of that day: five smithmagic runs ended « restock ended the run:
NotBack » and one « Travel », each on a door between the workshop and the marketplace. Refines D85, D89 and D609.*

- **Measured** on the owner's capture of 4 December 11:36 to 14:10, numbers and timings only. The client did not confirm 6 of
  D3B's 293 walks to the two doors (cell 402 of map 212601859, cell 428 of map 217056262), the server having shown each, and
  confirmed every other one, within 0.49 s and 0.93 s. Each of the 6 walked to a door's cell as another player did, whose own
  walk there had started 0.23 to 1.88 s first, and who went through the door 0.22 to 1.53 s after D3B's walk was shown. Of the
  27 other walks with another player at the door, none had both. The walk then ended unconfirmed, the door's way was left out,
  and none other led back: « NotWalked » then « NoPath ». In the « Travel » case the server refused the next walk, and the
  next walk it showed started from the unfollowed walk's first cell.
- **The market is not the cause.** The server answered the marketplace's leaving (`ExchangeLeaveEvent`), or the workshop's,
  60 ms before it showed the walk, alike on the walks followed and on the 6 not followed. The marketplace the client keeps
  drawn is another matter, not measured here.
- **Tried again.** A change ending « NotWalked » with the server still holding the walk is tried again, up to 3 times, after
  D3B's display time (500 ms), before its way is left out. Each try first lets the held walk go with a step aside (D89), then
  walks back to the door's cell; each is noted in the character's journal: « The game did not follow the walk out of map …:
  trying again (1 of 3) ». A change that went unanswered, or whose walk the server never showed, is left out as before.
- **Rejected.** D3B confirming the walk itself: D3B never confirms, the client does (D60), and a confirmation the client then
  also sent is not measured. Leaving out only the door: it is the one way between the workshop and the marketplace.
