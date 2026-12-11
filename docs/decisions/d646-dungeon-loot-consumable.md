# A dungeon's loot consumable (D646)

A part of [the decisions](README.md); each decision has one line in [the index](../decisions-index.md).

## D646: A dungeon profile keeps up a loot consumable's buff, used before a room's fight when the server shows it missing

*2026-12-07, outside the roadmap's steps, asked by the owner for the « dj noel » profile (dungeon 36). Builds on D501's
elixir, D525's rooms and D592's kept items.*

- **Measured** on the owner's captures of client 3.7.14.18 (3, 4 and 5 December, through mapping 33 and a throwaway reader
  of the alterations' fields), where the owner used item 29469 « Distribution de jolis cadeaux de Nowel » by hand between
  dungeon fights, several times a capture. The use is `ObjectUseRequest`; 61 to 66 ms later the server sends
  `AlterationAddedEvent` with alteration 423, then the stack's `ObjectDeletedEvent` or `ObjectQuantityEvent`, the stats and
  the weight. The alteration's field 1 is 2 for such a timed one, field 3 its end in milliseconds since 1970, rounded to the
  minute, an hour after the use, field 4 the grant's time. At that end the server sends information 1665 naming 423, and the
  next `AlterationsSnapshotEvent` no longer lists it; the snapshot on entering the game, and those between fights, list it
  while it runs. A use while it runs is refused with information 691 (an error), nothing spent.
- **Item to buff.** The pack's effect 2892 on an item's possible effects names the alteration its use grants: 423 for
  29469, 50 for D501's minor elixir; 290 items carry it. `ItemEffectCatalog.AlterationsOf` reads it, so no id is written in
  the code.
- **Made.** `DungeonSettings.Consumables`, « Consommable de butin » in the profile's care section: items of the consumable
  category whose use grants an alteration (`GameReferences.Boosts`, `SettingBuilder.OfBoosts`), the check refusing others.
  Before each room's fight, after the life regained (D525), the character waits once for the snapshot if none came, then,
  for each consumable none of whose alterations reads running (`CharacterState.Alterations`, D501), uses one carried in the
  bag and waits the answer's delay for the grant. A use that brought no grant counts; after 3 in a row the activity stops
  using that item, as D501's elixir. None in the bag, the journal notes it once a run (« … n'est pas dans le sac : le parcours
  continue sans son bonus ») and the fights go on. The chosen consumables are kept from the bank. A profile stored before
  reads none, the option off.
- **Scope.** The character running the profile alone uses its own; a follower does not.
- **Rejected.** A local timer from the use: the server says the grant, the state at login and the end, which CharacterState
  already follows; a timer would miss a use by hand and a restart. Listing the bag's items first in the picker: the editor
  has no inventory, so the list is the pack's.
- **Not measured.** The bot's own use in game; the other consumables, candies and the like, whose alterations may be of the
  permanent kind with no end, read as not running: the three-failure guard bounds what such an item costs.
