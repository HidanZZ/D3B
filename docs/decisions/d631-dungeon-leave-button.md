# A dungeon left by the game's button (D631)

A part of [the decisions](README.md); each decision has one line in [the index](../decisions-index.md).

## D631: A dungeon profile that skips the boss leaves the boss's room by the game's leave-dungeon request, no item carried

*2026-12-07, outside the roadmap's steps, asked by the owner, who clicked the button with D3B recording. Supersedes D621's
leave items; builds on D520, D528 and D621.*

- **Found.** The map's bar of the client shows, in a dungeon, a red leave button (`btn_leaveDungeon` in its code). The
  client's metadata names its request `DungeonExitRequest`, one of the names it keeps beside a nested type.
- **Measured** on the owner's captures of client 3.7.14.18, through mapping 32 and schema 1 with a throwaway reader of the map
  ids. The owner's click of 7 December, 19:44:08 UTC: the client sent `kgy`, 0 bytes, from room 66850816 of dungeon 37, its boss's
  room, the boss not fought; 64 ms later the server answered `MapCurrentEvent` with map 66192641, the map of the dungeon's keeper
  where the owner had entered, with no other request between. The two other `kgy` of all 26 captures, on 3 December, did the same:
  from room 66846720, map 66192641 after 73 ms, and from the boss's room 66850816, map 66192641 after 74 ms. `kgy` has a bool
  and a nested message of a bool and an optional int32, none of which the client set; no refusal was seen.
- **Made.** `DungeonExitRequest` in `Game/dungeons.proto`, pinned to `kgy` and `kgy.kgw` for 3.7.14.18: mapping format 33.
  In the boss's room, told as D621 says, the character sends it and waits for another map, at most the placing delay; the run
  is counted as by the exit, noted « Boss non combattu, sortie par le bouton « Quitter le donjon » », and the next starts at
  the door. Unanswered, it is sent again on the next step; after three, the run fails for the restart (« La demande de quitter
  le donjon n'a pas fait sortir le perso du donjon. »).
- **The potion dropped.** `DungeonSettings.LeaveItems`, its list in the editor and its rule, the checks that kept a character
  or a follower carrying none out of the dungeon, and the follower's wait without one are gone, and the recall potions are no
  longer kept from the bank. A profile stored with `LeaveItems` reads as before, the key ignored.
- **Followers.** `BotActivity.SkipsDungeonBosses` replaces `DungeonLeaveItems`: its master out of a dungeon its profile
  leaves before the boss, a follower standing in one of its rooms sends the request itself.
- **Rejected.** Keeping the potion as a fallback: the button's answer came three times out of three within 74 ms, from the
  boss's room twice, while the potion's use was never measured (D621); a fallback would keep the carried-item gate that stops
  a loop with no potion left, for a case not seen. Trying the request then the potion only for dungeon 36: the button is the
  client's for every dungeon, and its request names none.
