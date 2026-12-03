# Smithmagic's workspace (D606)

A part of [the decisions](README.md); each decision has one line in [the index](../decisions-index.md).

## D606: The smithmagic workspace sets each line on a slider beside the runes at hand, counts the run's kamas at the marketplace's prices, bounds a run by runes and kamas, paces it x1 to x3 never below D3B's pause, and sums it up once over

*2026-11-29, outside the roadmap's steps, the owner's ask after D604: "unreasonably ambitious", icons for the runes and the
lines, sliders, the runes' prices from the marketplace. Builds D603, D604, D605; leans on D154, D265, D343.*

- **The lines.** Each row shows the characteristic's picture, its value now and range, its target as a field and as a slider
  over the natural range (`RuneLineSlider`: the value now filled and marked, DofusFM's overmage threshold, `MaxForOver`, marked
  by a triangle when it falls inside the range below the target, the target a thumb to drag, click, move with the keys or
  double-click to the maximum), the normal, Pa and Ra runes the bags hold for it, and a warning when the line still wants
  raising and none is at hand. Presets set every line not ignored at once: maximum, middle, value now, minimum. DofusFM's
  choices are unchanged: the workspace only reads them.
- **The characteristics' pictures**, measured on client 3.7.14.18: the table of characteristics names each one's picture in
  `asset` (`tx_vitality`), a DXT5 sprite of 64 pixels on its own texture in `aa/StandaloneWindows64/uiassets_assets_2x`; 55
  characteristics name one, 52 are there (`tx_damage`, `tx_spells`, `tx_weaponDamage` are not of that size or format). The
  extractor halves them to 32, as the items' (D265), into a pack entry of their own, `icons/characteristics`, keyed by the
  characteristic. **No format bump**: a pack written before has no such entry and draws the lines without pictures.
  Rejected: a seventh table in `IconCatalog`, which would change its layout and make every older pack lose all its icons.
- **The costs.** A rune's price is the freshest the marketplace showed a bot (`IItemPrices`, D605); the run counts each rune
  at its price as its result came (`SmithmagicSession`), and a rune of no known price costs nothing and is counted apart, so
  that the kamas said are never more than were spent. A price older than a day is said stale. « Refresh rune prices » asks
  the character's open marketplace (`IMarketRefresh`) for every tier of the lines of the setup shown and of every setup saved:
  the player refreshes at the marketplace, the workshop closed. Disabled, with why, without a marketplace open or without the
  service.
- **The budgets**, saved with the setup beside the stop on drop: at most so many runes, at most so many kamas. The rune that
  would go past either is never passed: the run stops as the player's stop does, and says which. Rejected: counting a rune of
  no price at an estimate, which would stop runs on a guess.
- **The pace**, saved with the setup, x3 the fastest as D3B ran: x3 waits D3B's own pause between two steps
  (`Delays:BetweenSteps`, the least the client follows, D154), x2 and x1 that pause twice and three times
  (`SmithmagicActivity.PauseOf`). Chosen on a setup saved, it is saved alone at once and applies from the next rune. Rejected:
  the earlier tool's 0.25 s divided by the speed, which goes below the measured least.
- **The run** shows the rune in flight with its picture, the runes passed and their pace a minute, SC, SN and EC with their
  shares, the magic pool and its sparkline over the last 60 runes, and the last 12 runes with their pictures, the line's move
  in colour, their outcome and cost. Once over, a summary takes its place: why it stopped (done, exo found, a line dropped, a
  budget, paused, stopped, an error), how long, the runes used by kind with their cost, the outcomes, the kamas, and the lines
  against their targets. A run that ends of itself is toasted as such; the app has no sound to play, so none is.
- **The setups.** The list saved is searched by name, each row its item's picture, level, run and lines; one may be copied to
  the item in the workshop when it is of the same type, its lines read against the other's (`SmithmagicSetup.CopyTo`). A setup
  exports to a JSON file as the folder keeps it and imports back: shown unsaved for the item in the workshop when it is that
  item or one of its type, else saved as its own item's. Ctrl+S (Save all) saves the setup shown, and only it: saving lets
  the run spend runes, which the player then sees. A saved setup changed and not saved again says that the run still reads
  the saved one; while its item is out of the workshop it is kept as a draft, said once, and comes back with the item.
- **The narrow window**: below 860 pixels of workspace, the run's column goes under the setup.
