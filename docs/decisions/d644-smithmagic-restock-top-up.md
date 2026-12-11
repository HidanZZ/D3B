# The smithmagic restock's top-up (D644)

A part of [the decisions](README.md); each decision has one line in [the index](../decisions-index.md).

## D644: A smithmagic restock's trip also tops up each usable rune under a share of its lot, 25 % unless the setup says otherwise, the queue's other objects' runes too

*2026-12-05, outside the roadmap's steps, the owner's answer to the trips D642 measured. Refines D621, D623, D637, D640 and
D643.*

- **Measured** on the owner's capture of 4 December 11:36 to 14:10 (D642): from 11:48 to 14:03 the run opened the runes'
  marketplace 142 times and bought 167 lots, one rune a trip, often a trip every 15 to 60 s. Its 14,964 uses of the 14 runes it
  bought, replayed in their order from the bags it started with, give 166 trips buying only the rune out; 88 topping up the
  others under 10 % of their lot; 49 under 25 %, for 3 lots more; 29 under 50 %; 20 under a whole lot, for 10 lots more.
- **The rule.** A restock still starts only when a usable rune is out (D621). The same trip then buys one lot of each other
  usable rune the bags hold fewer of than the share of its lot (`RestockSetup.TopUpBelow`, `IsLow`), a rune none of which is
  left as before. Each by its own lot, its cap and the setup's price rule; the run's spending limit and kamas budget bound
  them all (D623). Only the runes it buys are listed (D640). The usable runes are DofusFM's for the setup (D637), its exo's
  rune in an exo run.
- **The queue** (D643). A run playing its character's queue tops up the runes of each other object not done whose setup
  restocks too, each read by that setup's lots, caps and share. A setup whose restock is off is the player's to stock.
- **The setup.** « Compléter sous » in the restock section, from 0 to 100 % of the lot, 25 % by default; 0 buys only the
  runes out, as before. A setup saved before reads 25 %.
- **The journal** notes the runes topped up after the trip, « Le réassort a aussi complété Rune Vi, Rune Cha ».
- **Rejected.** A share of the setup alone, for the queue: its other objects' runes would be bought by lots their setups do not
  name. Topping up to a whole lot: 20 trips instead of 49, for 7 lots more held, kamas the player may want elsewhere; the
  share is the setup's to raise.
