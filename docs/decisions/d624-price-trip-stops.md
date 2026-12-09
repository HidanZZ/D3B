# The price trip's stops (D624)

A part of [the decisions](README.md); each decision has one line in [the index](../decisions-index.md).

## D624: A price trip routes an item only to a marketplace kind whose opening listed its type, seeks each marketplace on its hint's map then one door away, and skips one that is not found, does not open or closes, saying why, then goes on and comes back once

*2026-11-30, outside the roadmap's steps, a bug the owner met in game: the multi-marketplace price trip of D622 stopped in
Astrub after Bonta's resources' marketplace and never came back. Refines D622; leans on D620, D621.*

- **What happened.** The owner's capture of 2026-11-30 11:13 (client 3.7.14.18) and the character's journal: from the farming
  page in Bonta the trip read the equipment's (interactive 314, map 212600837), the consumables' (315, 212600839) and the
  resources' (313, 212601350) marketplaces, then took a zaap to 191105026 and scrolled to 191105028, the hint of Astrub's
  cosmetics' marketplace (picture 229), and sent nothing more. A drop of the farming list, of a cosmetic type (super-type 22,
  which D622 guessed for the cosmetics' marketplace), made that stop. The map's information there names seven elements, none
  of interactive 381 (`-1`, 105, 300, `-1`, 254, `-1`, 1); element 537304 offers skill 184, a door, and the world graph leads
  from 191105028 into two insides at its coordinates, 192417794 and 192675846. The trip found no element, ended with
  `NotOpened` where it stood, by D620's rule, and the player, seeing it stand there, took over; a second press there ended at
  once the same way.
- **The kinds measured.** The same capture opened the consumables' marketplace: the server listed 38 types (12, 13, 25, 33, 37,
  42, 43, 49, 69, 74, 75, 76, 79, 86, 89, 94, 100, 112, 165, 166, 172, 173, 176, 184, 188, 200, 214, 216, 218, 223, 226, 236,
  261, 291, 293, 302, 303, 310), read with a decoder never committed printing ids only; the resources' and equipment's came again
  as D622 kept them. `Marketplaces.KindOf` now routes an item only by the lists of the four kinds opened (runes, resources,
  equipment, consumables). An item of another type, or one the pack lacks, is left out before leaving and said
  (`ItemPriceFetch.Unsold`); the creatures', souls' and cosmetics' kinds stay placed by their hints, never routed to by a guess.
- **One door away.** A hint stands in front of its marketplace, not always on the map that holds it, as D621 found for the
  smithmagic workshops. The trip goes to the nearest hint's map of a kind, as before, and seeks the marketplace's element
  there, then in each inside a door of that map leads into (`WorldInsides`), a journey of its own walking, each for the bot's
  answer delay (`Delays:Answer`): the server names the elements only once the character stands on the map.
- **A stop that fails is skipped.** On a trip of several stops (`IItemPriceTrips`), a marketplace not found, not opening within
  the answer delay or not as the kind sought, or closing while its prices are read, is skipped (`MarketStopSkip`, `MarketStopEnd`:
  `NotFound`, `NotOpened`, `Closed`); the character leaves any dialog left open, goes on to the next stop, and comes back once.
  The app shows each stop skipped and why, and the items left out, as warnings after the count of prices read. Every wait of
  the trip is bounded by the bot's delays: the journeys by their own budget, the element, the opening and each price by
  `Delays:Answer`. The runes' trips (D619, D620) keep ending where they stand, their caller deciding what follows.
- **Rejected.** Keeping the guessed types and only skipping the stop: the trip would still go across the world for a marketplace
  that may not sell the item. Placing every kind's marketplace on its hint's insides, as the workshops' are: the runes',
  resources', equipment's and consumables' marketplaces stand on their hints' maps in Bonta, and the runes' hint's map has an
  inside that is a workshop. Choosing the nearest marketplace of a kind by walking only: the zaaps are the shortest way there, as
  banking's journeys take them.
