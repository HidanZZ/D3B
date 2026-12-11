# Smithmagic (D617)

A part of [the decisions](README.md); each decision has one line in [the index](../decisions-index.md).

## D617: Smithmagic forges the item the player put in the workshop, one rune at a time, as the DofusFM strategy of the owner's earlier tool chooses them, fail-closed

*2026-11-29, outside the roadmap's steps, the owner's ask to bring his earlier tool's smithmagic into D3B, its strict chooser, its
experience mode, prices, logs, crafting and the walk to a workshop left for later. Builds D9, D11, D24, D60, D87, D98.*

- **Ported.** The earlier tool's DofusFM chooser and its exo chooser, its catalog of ordinary runes, its line plans, the reading of
  the workshop into a snapshot and the classification of a result into SC, SN and EC, pure, in `D3B.Bot.Smithmagic`, with their 78
  tests, the same inputs giving the same rune, done or pause. The tests of the strict chooser, not ported, are left out.
- **The pack.** It held no item's effects but weapons': format 17 adds `items/effects`, every item's `possibleEffects` (effect,
  dice, value). A rune's bonus is its first effect raising a characteristic, its weight that bonus times the effect's power rate,
  as the tool read DofusDB; the tool's one override, the hunting rune's, is not needed, its effect raising no characteristic in
  the client's table. The exos are an enumeration whose values are their characteristics, read in client 3.7.14.18's tables: AP
  1, MP 23, range 19, summons 26, and the spells' damage 123 (`dealtDamageMultiplierSpells`, effect 2812, Rune Do Per So 18722);
  each exo's rune is its characteristic's normal rune of the catalog, never named.
- **Measured** on the owner's capture of 2026-11-29, client 3.7.14.18, by a throwaway probe printing counts and game ids only:
  the workshop opens with the inventory whole (`InventoryContentEvent`), then an event naming the skill (`WorkshopStartedEvent`,
  `jyz`); the bank's resources ticked send the inventory whole again, holding them. The item put in comes by
  `ExchangeObjectsAddedEvent` with the magic pool. A rune is applied by one request (`ExchangeObjectUseInWorkshopRequest`, `jxu`,
  38 times: the stack, true, a quantity of 1); the server puts the rune in the workshop (an `ExchangeObjectsAddedEvent` too),
  lessens or deletes its stack, and gives the result (`SmithmagicResultEvent`, `kco`): 1 the rune's line not raised, 2 raised in 36
  of 38, the pool and how it changed, kept, gained or lost, 38 of 38, and the item whole in its fourth field, 38 of 38. An item's
  effect names its effect in its tenth field and its value in the oneof's fifth, 302 of 302.
- **Made.** `SmithmagicActivity`: the player opens the workshop and puts the item in; the run plays in it
  (`BotActivity.PlaysInOpenDialog`) and loops: read, choose, apply, wait for the result, classify. It fails closed on another item
  than the profile's, an exo of a natural line, a workshop it does not understand, a result that contradicts itself or none; the
  player's hand in the workshop, a rune or a move, stops it. A rune sent is never cut: a stop waits for its result. A standard run
  may stop once AP, MP or range went down; an exo run is done once its line is on. The profile: the item, its lines (a new setting
  kind, `RuneLines`: floor, Pa, Ra and priority A to D a line, its range and its value in a bot's workshop shown), the run, the exo
  and the stop. The character's tab shows the lines against their floors, the runes, SC, SN, EC and the pool (`ActivityReport.Lines`).
- **The mapping.** Format 28: `ObjectItem.effects`, `ObjectEffect`, the magic pool and objects of `ExchangeObjectsAddedEvent`, and
  the four messages above, pinned for 3.7.14.18; the mapping holds on the build's schema with the capture.
- **Not measured.** A run of the bot in game: the activity was tested on the fake game only. Whether the server answers a rune the
  bot sends, rather than the client, as it did the client's; the inventory still holding the bank's resources once the workshop
  closes, which `InventoryContentEvent` makes the character's state believe it carries.
- **Rejected.**
  - The rune put in the workshop then the exchange made ready, the tool's own way on 3.6.10.10: the client applies a rune by one
    request, which the capture measured; the step to make ready is a count no capture holds.
  - A table of the runes in the code: game data committed; the pack holds them.
