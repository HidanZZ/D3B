# A dungeon left before its boss (D608)

A part of [the decisions](README.md); each decision has one line in [the index](../decisions-index.md).

## D608: A dungeon profile may leave each dungeon from its boss's room with a teleport potion, the boss not fought, and count the run

*2026-12-03, outside the roadmap's steps, asked by the owner for the « dj noel » profile, dungeon 36 (the Sapik's, the
Christmas dungeon): fight every room but the boss's, leave, and loop. Builds on D520, D524, D525, D526, D528, D529, D606.*

- **Measured** on all of the owner's game captures (client 3.7.14.18) with throwaway tools. The rooms of dungeon 36
  (66585088, 66586112, 66587136, 66588160, 66589184) and of dungeon 37 hold no NPC and no interactive element: the client
  offers no way out before the boss's room but an item. Dungeon 36's exit NPC 795 stands on map 66590208, after the boss. Each
  room's win moves the character to the next room, unasked, through a fight map at the room's id plus 4. The group of room
  66589184 held the boss, monster 1179, in all 139 of its shows, and no other room's group held it; in dungeon 37 the boss,
  monster 872, is in room 66850816, though the table lists 66846720 last and it was visited first: the table's order of rooms is
  not the order of visit. 61 of the table's 187 dungeons name no boss.
- **Not measured.** No capture holds a teleport potion used, in a dungeon or anywhere: every `ObjectUseRequest` was a
  resource bag, a Potion Torboyo, a Christmas gift (27734, 27735, 29469) or a barrel. That the server lets the potion be used
  in the boss's room before its fight, the answer it sends and the map it moves the character to are taken from the use of
  food (D156) and the potion's description, not seen.
- **Made.** `DungeonSettings.SkipBoss`, off by default, and `LeaveItems`, the items of type 43 « Potion de téléportation »
  in the order they are tried, by default the Potion de Rappel 548 and its bound one 27482 (the cities' 6964, 6965, 27480 and
  27481 can be picked). On, in a dungeon whose table names a boss, the room whose shown group holds one is the boss's: the
  character uses the first of the items it carries (`ObjectUseRequest`), waits for another map, notes « Boss non combattu,
  sortie par <item> » in the journal, and the run is counted as by the exit's NPC (`Runs`, its rooms, its pods); the next run
  starts at the door as before. A dungeon whose table names no boss is run as before. A character carrying none of the items
  is not taken to the dungeon (« The character carries none of the profile's items… », final), and nor is a group with a
  follower carrying none; in the boss's room, none left fails the run. The items are kept from the bank's deposits as the keys.
- **Followers.** Each leaves with its own item (D528, D529): `BotActivity.DungeonLeaveItems` names the master's items, which
  a follower reads while in the dungeon behind it. Its master out, a follower standing in one of the dungeon's rooms uses its
  first carried item instead of seeking the exit's NPC; with none it says « Waits in the dungeon: no item to leave it behind
  <master> ». The editor shows the flag with the help « each loop uses one key and one leave item », and the item list only
  while it is on.
- **Rejected.** Leaving from the room before the boss's after its win: the server moves the character on in the win's
  millisecond, so the boss's room is where it stands; the potion is used there before any fight. Telling the boss's room by
  its place in the table's rooms: measured wrong in dungeon 37. Walking back to the door or abandoning the dungeon some other
  way: no element nor NPC offers it. Fetching potions at the bank: the activity fetches no key there either; the profile's
  character carries its own.
