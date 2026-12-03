# Smithmagic's item setups (D604)

A part of [the decisions](README.md); each decision has one line in [the index](../decisions-index.md).

## D604: A smithmagic profile names no item: each item's setup is saved once for every item of its kind in the project's folder, the run waiting, with no rune spent, until the item in the workshop has one

*2026-11-29, outside the roadmap's steps, the owner's ask after D603, as his earlier tool kept one setup by item and read it
against the item's ranges; Pa and Ra permissions and the priorities A to D replaced by an « Ignore » box, his choice. Refines
D603; builds D296, D573.*

- **Made.** The smithmagic profile holds no setting: the player makes one, gives it to the character and presses Play. Each step
  finds the item in the workshop and its setup (`SmithmagicSetup`: each line's floor or that it is ignored, the run, its exo and
  the line whose drop stops it), read against the item's lines now (`Reconcile`: a line gone is left out, a new one takes the
  earlier tool's default, the middle of its range). Without one, the run spends no rune and waits; the character's tab shows the
  item's setup, its lines' values now, and Save. A setup saved, or another item put in, applies from the next rune, never the one
  in flight. The tab also lists the setups saved, each to delete. The setting kind `RuneLines` and the profile's item go.
- **Where.** `SmithmagicSetups`, a JSON file each, `<project>/smithmagic/<item>.json`, beside the profiles, routes and behaviors:
  the player's own work, shared or versioned as they are; read whole as the host starts, written aside then moved. Rejected:
  D3B's database, which holds what the bots learn, not what the player makes, and would need a migration for a list of records.
- **Measured** on the capture of D603: the item taken out comes by an event of its own (`ExchangeObjectRemovedEvent`, `kcx`,
  its uid in the third field, 3 of 41; the other 38 the rune just applied), pinned for 3.7.14.18; the item put in comes by
  `ExchangeObjectsAddedEvent`. Moving an object in the workshop is no longer the player's hand: the run takes the next item.
- **Ignore.** DofusFM read the priority only to leave a line of priority D out of its goals; the earlier tool's Pa and Ra
  permissions and its priorities A to C were its strict chooser's, which D3B does not port. A line ignored is left out as priority
  D was; the ported tests' D lines are ignored lines, their A to C lines not, and every one chooses the same rune.
- **Rejected.** The setup in the profile, as D603 had it: a profile by item, and the item named before it is even in the workshop.
