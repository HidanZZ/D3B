# Smithmagic's restock (D621)

A part of [the decisions](README.md); each decision has one line in [the index](../decisions-index.md).

## D621: A smithmagic run lacking a rune may buy it on the nearest runes' marketplace, off by default, a lot at a time at the price just listed and within caps and a spending limit, then comes back to the same workshop, or ends saying why

*2026-11-29, outside the roadmap's steps, the owner's ask after D620: the run restocks its runes by itself, safety first. Builds
D79, D83, D617, D618, D619, D620; leans on D2, D154.*

- **Measured** on the owner's capture of 2026-11-29 21:25 local, client 3.7.14.18, with a decoder never committed that printed ids
  and numbers only: three purchases, a lot of 1 then twice a lot of 10. The client buys by `MarketBuyRequest` (`kbf`): the lot's size
  in its first field, the offer's id in its third, which the item's listing gives in its offer's third field (`MarketOffer.uid`), and
  the lot's price in its fifth, the price that listing gave. The server answers 60 to 77 ms later in one millisecond: the offer as it
  now is (`MarketOfferUpdatedEvent`, `kas`: prices, item, type, offer), the kamas left (each time less by the lot's price exactly),
  the stack bought added to, the weight, a text, then the result (`MarketBuyResultEvent`, `jzx`: the offer and true). `kas` also came
  once with no purchase, for the item followed. The rune's marketplace of map 212601859 is listed there as interactive 318 offering
  skill 355, whose use (no duration) opens it to buy; the client's hints place it on that very map, picture 220 of their category 2,
  on five maps in all. Pinned for 3.7.14.18, mapping format 31; `scripts/mapping.cs` holds with the 5 captures, 0 frames not
  understood. **Inferred**, not measured: the request's other fields, the result's first field (an enumeration of six values, a
  refusal's reason likely), and what the server answers a refused purchase or a lot bought by someone else meanwhile.
- **Buying** (`MarketBuying`): a lot is bought only at the price the marketplace lists just before, the item followed, listed,
  `Delays:BetweenSteps` waited, then bought, then no longer followed, as the client moves from an item to the next; never when that
  lot costs more than its cap times its size, more than the kamas left to spend or in the purse, or more pods than the character can
  carry. A purchase sent is always waited for, a stop included, so that what was paid is known. `BuyAsync` returns the outcome, the
  price listed, the kamas the purse lost and the quantity that came.
- **The setup** (`RestockSetup`, saved in the item's JSON file, off unless turned on, a setup saved before reading as off): the
  quantity each rune is brought to (100 by default), the cap of one rune's price, automatic (the price known before the trip plus a
  margin, 20 % by default, a rune of no known price not bought) or set by hand for each rune (a rune with none not bought), and a
  spending limit for the run's purchases (100,000 kamas by default). The kamas budget of D620 counts the purchases too, beside the
  runes used at their prices: a rune bought then used counts twice, so that the budget is never passed. The session keeps the
  purchases and their kamas apart from the runes used.
- **The trip** (`RestockTrip`): when DofusFM chooses a rune no stack holds (`StrategyPause.MissingRune`) and the setup restocks, the
  run remembers the workshop (its map, the element of that map offering the skill it opened with, the nearest to the character, and
  the item), and leaves only if the rune lacking has a cap and a runes' marketplace can be reached, zaaps allowed as the bank's
  journey allows them. Out of the workshop the item comes back to the bags; the journey goes to the nearest marketplace the hints
  place; each rune is listed once to choose its lot, the one that brings it to the quantity for the fewest kamas within its cap,
  then its lots are bought one by one. The rune lacking comes first, then the run's other runes below a fifth of the quantity (its
  reorder point). The marketplace left, the run goes back, opens the same element and puts the same item in, then goes on.
- **Ends.** A purchase stopped by the spending limit, the budget, the purse or the pods, or the rune lacking still lacking (too
  dear, of no offer, refused), ends the run back in the workshop, the item in it, as a budget stops it. The journey, the marketplace
  or the workshop failing, or the marketplace closing, ends it where it stands, final, the item in the bags. Never a second try:
  a trip that brought none of the rune lacking ends the run, and each trip spends from the same limit. The reason is said
  (`SmithmagicSession.RestockEnd`, the run's text).
- **The workspace**: a Restock section beside the run's options (its switch, the quantity, the price rule with its margin or a cap a
  rune, the spending limit), the trip in the run's panel (to the marketplace, buying with the rune's lots, back, and the rune's lot
  in the run's text), the purchases listed apart from the runes used, in the costs, in a list of their own and in the summary.
- **Not measured in game**: nothing of it ran in the game. The bot's own purchase, the trip and the workshop reopened by the bot
  were tested on the fake game only; which marketplace is the nearest rests on the hints' maps being where the element is, measured
  on one of five.
- **Rejected.**
  - Buying at the price a refresh saw earlier: the price moves between two clicks; the listing just before is the only one bought at.
  - The automatic cap from the price listed at the marketplace: the trip's own listings are recorded as the freshest prices, so a
    cap read from them would follow any price up. It reads the prices known before the trip.
  - Every tier of every line restocked: the run's own runes, those it passed and the one lacking, are what it spends.
  - Staying at the marketplace, or going back, after a failure on the way: the run ends where it stands and says why, the player's
    to take over.
